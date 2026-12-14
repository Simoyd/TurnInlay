# Repo Map

This note is the short wayfinding guide for the current repository layout. It is not a plan archive; use `plans/README.md` for current and historical execution records.

This map describes path roles and test intent. It does not claim that a component works or that a test project proves product fitness. Public functional status is in `docs/reference/alpha-status-and-known-limitations.md`.

## Top-Level Layout

| Area | Purpose |
| --- | --- |
| `OpenCodeAvalonia.sln` | Root solution for product, sample, and test projects |
| `AGENTS.md` | Canonical agent operating contract with WSL workflow parameters, write-boundary, and completion-integrity policy |
| `README.md` | Public front door and quick build/run path |
| `LICENSE` | MIT license |
| `NOTICE` | Upstream OpenCode attribution and non-affiliation notice |
| `SECURITY.md` | Security-unaudited posture and GitHub Private Vulnerability Reporting route |
| `SUPPORT.md` | Best-effort/no-SLA support posture |
| `Directory.Build.props` | Shared .NET build properties for repo projects |
| `.gitattributes` | WSL-first LF line-ending and binary-file policy; add CRLF exceptions only after a concrete Windows tool requirement is proven |
| `.gitignore` | Ignored build, tooling, credential and local artifact paths |
| `scripts/privacy-guard.py` | Offline parent Git hooks and outgoing-history gate; [installation and checks](../playbooks/agent-workflow-scripts.md#parent-privacy-checks) |
| `.gitmodules` | Records the `upstream/opencode` submodule path and remote |
| `run-windows.cmd` | Windows launcher for the Zellij sample host from the WSL checkout; side-effecting because it can run the .NET sidecar ensure tool and copy the dev sidecar |
| `debug-windows.cmd` | Windows launcher for DebugHost with diagnostics enabled from the WSL checkout; side-effecting because it can run the .NET sidecar ensure tool and copy the dev sidecar |
| `opencode-dev-windows.cmd` / `opencode-dev-wsl.cmd` | Manual/operator source-dev OpenCode provider-setup launchers; side-effecting interactive TUI/CLI routes that direct-exec repo-selected custom artifacts only |
| `run.bat` / `debug.bat` | Older simple local pass-through launchers |
| `.github/copilot-instructions.md` | Thin pointer back to `AGENTS.md` |
| `docs/architecture/` | Current truth, product boundary, repo wayfinding, and explanatory architecture notes |
| `docs/decisions/` | Durable decisions and policy records |
| `docs/playbooks/` | Repeatable operating procedures, including the write-mode C# LSP broker route |
| `docs/reference/` | Host-facing contracts, release posture, compatibility, and acceptance criteria |
| `plans/` | Dated execution records and gap ledgers; see `plans/README.md` before relying on an old plan |
| `scripts/` | Repo-local helper scripts, including measured tests, sidecar preparation, permanent-upstream bootstrap, ordinary WSL offline allocation/upstream-first parent closeout/task-only cleanup, guarded local commits, and operator-owned PowerShell publication/recovery |
| `tools/` | Repo-owned non-product console tools, including the .NET current-RID dev sidecar ensure tool, opt-in UI snapshot vision runner, manual real-provider headless smoke runner, and write-mode C# LSP broker |
| `src/` | Product code |
| `samples/` | Debug/proof and sample-host code; the DebugHost is separate from the early richer Zellij sample host |
| `tests/` | Automated verification, including Windows PowerShell workflow guards and Linux local-`dev_local` workflow-policy checks |
| `upstream/opencode/` | Forked OpenCode submodule used for inspection and additive generic runtime seams |
| `artifacts/` | Ignored repo-local generated sidecar/cache outputs; not a source or handoff directory |

## Project Map

| Path | Current role |
| --- | --- |
| `src/OpenCodeAvalonia.Core` | Normalized contracts, message models, optional tool display descriptors, capabilities, approvals/questions, snapshots, composer/action/navigation/visible-context/compaction contracts, and session interfaces |
| `src/OpenCodeAvalonia.Controls` | Reusable Avalonia `OpenCodeControl`, scoped `OpenCodeControl.Resources.axaml` and `OpenCodeControl.Styles.axaml` dictionaries, concern-based code-behind partials (`SessionLifecycle`, `Transcript`, `Composer`, `CommandPalette`, `StartupOverlay`, `XamlHelpers`, and `SessionTypes`), view-model state plus rendering/diagnostics partials, focused internal transcript/message/detail/text/render view-item files, markdown/syntax/model-display helpers, transcript projection/key helpers, diagnostics snapshot builder/redactor helpers, black-box lifecycle, composer UX, runtime-action affordances, visible-context UX, and host-facing control events |
| `src/OpenCodeAvalonia.Runtime` | Native V2 adapter, exact stamped-dev immutable launch/leasing, `/api/event` hub and native reducer, lazy session/inbox lifecycle, catalog/actions/Forms, canonical current/selected transcript read models, typed child receipts, staged/visible context, schema-3 references and `OpenCodeRuntimeSessionRunner`; root session plus `NativeActions`, `NativeChildren`, `NativeContext`, `NativeHistory` and `NativePersistence` partials |
| `samples/OpenCodeAvalonia.DebugHost` | Current runnable one-control debug/proof host with host-owned configuration/navigation, delegated external opens, optional host approval/question bridge routing, visible-context helper, opt-in local HTTP diagnostics, side-by-side control/debug layout, shared sample-common managed WSL picker embedding, and Debug current-RID dev-sidecar ensure step |
| `samples/OpenCodeAvalonia.SampleHostCommon` | Narrow sample-host UI support project for shared picker components and sample DTO/seam types only; it must not own session lifecycle, runtime startup policy, shell persistence/recovery, pane switching, or orchestration |
| `samples/OpenCodeAvalonia.Sidecar.targets` | Shared DebugHost and Zellij SampleHost MSBuild imports for the development sidecar, managed Ubuntu distro validation and build/publish packaging. |
| `samples/OpenCodeAvalonia.ZellijSampleHost` | Early richer non-packable Zellij-style sample shell with host-owned sample tabs, compact workspace bar/header toggling, workspace paths, pane overrides, sample-local `swap_tiled_layout` parsing/layout cycling, constructor-seeded pane auto-start, dynamic sample pane add with immediate startup plus hold-to-close visible pane removal for layout testing, pane chrome in the reusable control toolbar, shared sample-common managed WSL picker embedding in workspace/pane target dialogs, no sample-local built-in sidecar reset/retry after runtime startup failures, visible pane-workspace retarget affordance for not-started/startup-failed/configuration-blocked panes, separate recoverable configuration-blocked startup state, pane-scoped empty-session workspace switching for started panes, default manual-smoke shell-state persistence/recovery with opt-out/reset/custom-state switches, close-time shutdown of started/pending panes, Debug current-RID dev-sidecar ensure step, and real `OpenCodeControl` instances without claiming later archive/retention/parity/provider/live-validation work |
| `tools/OpenCodeAvalonia.SidecarEnsure` | Non-packable .NET console tool that replaces the normal PowerShell sidecar ensure path for sample Debug builds and Windows launchers while preserving current-RID custom sidecar provenance/cache behavior; also emits the managed Ubuntu WSL `linux-x64` package archive/manifest for explicit app-output content |
| `tools/OpenCodeAvalonia.OpenCodeLauncher` | Package/dev native-client and opt-in API connection helper; borrows a matching enabled profile owner or starts a verified foreground owner, and exposes explicit stdin-scoped native HTTP/SSE/RPC access without returning runnable resolved paths to scripts |
| `tools/OpenCodeAvalonia.UiSnapshots` | Non-packable UI snapshot vision runner that uses tool-local sanitized fixtures, Avalonia.Headless, Skia rendered-frame capture, manifest output, and a self-contained gallery under ignored `.ui-snapshots/` for opt-in visual review |
| `tools/OpenCodeAvalonia.LiveSmoke` | Non-packable manual real-provider observation runner that requires one explicit prompt, copies propagated source-dev config/auth into an ignored run-local environment, verifies an exact live agent/model/variant catalog selection, submits once through the repo-selected custom sidecar, captures periodic real-control Avalonia.Headless frames plus bounded redacted runtime/task/child-state evidence, and never treats response content or model behavior as acceptance criteria |
| `tools/OpenCodeAvalonia.LspBroker` | Non-packable repo-local C# LSP broker for write-mode task-worktree semantic queries through a loopback/token worker keyed by canonical root, solution, and resolved `csharp-ls` identity |
| `tools/OpenCodeAvalonia.DumpMcp` | Standalone generic CDB direct-path/concurrent-session transport, idle cache/refresh, private results and operator-owned transport checks; no operation catalogue, import prerequisite, tool pin or private installation |
| `tests/OpenCodeAvalonia.DumpMcp.Tests` | Deterministic HTTP MCP, boundary/grammar, raw paging/retention, import/inbox, jobs and native Linux child-fixture tests; not Windows analyzer/Job Object proof |
| `tests/OpenCodeAvalonia.Core.Tests` | Contract and model tests |
| `tests/OpenCodeAvalonia.Controls.Tests` | Headless control, transcript, composer, lifecycle, and UI projection tests; `OpenCodeControlTests` is split into focused partial files with shared fixtures/helpers |
| `tests/OpenCodeAvalonia.Controls.Shaping.Tests` | Isolated Avalonia.Headless + Skia proof split between package-controlled real Inter shaping for objective/default-ignorable/distinct-typeface/BiDi integration and a deterministic real `ShapedBuffer`/`ShapedTextRun` multi-character cluster formatted by Avalonia and consumed by production collapse, without replacing the canonical Controls test host backend |
| `tests/OpenCodeAvalonia.Runtime.Tests` | Canonical native V2 reducer/transport/session/tool-fact and selected-artifact regressions, retained identity/provisioning/security and generic infrastructure suites; no separate Native test project. Current proof is in current-state; bounded A–H history is in the linked evidence record. |
| `tests/OpenCodeAvalonia.DebugHost.Tests` | Debug-host composition, configuration, external-open, visible-context, autosave, host-owned navigation, layout/accessibility metadata, and debug diagnostics tests |
| `tests/OpenCodeAvalonia.ZellijSampleHost.Tests` | Headless parser, layout-engine, settings, sample-shell composition, default seeded startup with test lifecycle delegates, default shell-state persistence/recovery/quarantine/reset/no-state proof, close-shutdown, managed WSL picker/retarget proof, and pending-operation button proof for the early Zellij sample host without launching or provisioning the sidecar |
| `tests/OpenCodeAvalonia.LspBroker.Tests` | Fast unit/fake-server-style tests for broker path guards, command parsing, state identity, loopback/token security, JSON-RPC framing, LSP initialize payloads, server-request policy, document sync, and output formatting |
| `tests/OpenCodeAvalonia.LiveSmoke.Tests` | Deterministic no-provider tests for Live Smoke option bounds, required prompt parsing, exact target fail-closed checks, operational completion rules, and private run-local profile copying |

Rejected/not-present paths: `samples/OpenCodeAvalonia.SampleHost`, `samples/OpenCodeAvalonia.SampleOrchestration`, `tests/OpenCodeAvalonia.SampleHost.Tests`, and `tests/OpenCodeAvalonia.SampleOrchestration.Tests` are not current projects or path-map entries. Do not recreate the old `SampleHost` path, and do not create sample orchestration from historical canonical-layout plans or future sample-host work. Common runtime/session/control integration belongs under `src/`, not a layered sample project. Narrow shared sample UI helpers may live under `samples/OpenCodeAvalonia.SampleHostCommon` only when they remain lifecycle-neutral picker/demo support.

## Placement Table

| If changing or adding | Put it here | Do not put it here |
| --- | --- | --- |
| Public normalized contracts and host-facing DTOs | `src/OpenCodeAvalonia.Core` | Samples or raw upstream-specific UI code |
| Reusable Avalonia control UI | `src/OpenCodeAvalonia.Controls` | Sample shell projects |
| Runtime startup, sidecar, session, HTTP/SSE, snapshots, catalog integration | `src/OpenCodeAvalonia.Runtime` | Sample orchestration or sample-only managers |
| One-control smoke/debug behavior | `samples/OpenCodeAvalonia.DebugHost` | Product assemblies unless reusable |
| Zellij-style host-owned layout sample behavior | `samples/OpenCodeAvalonia.ZellijSampleHost` | `OpenCodeControl` or product contracts |
| Shared sample-host picker/demo UI support | `samples/OpenCodeAvalonia.SampleHostCommon` | sample orchestration, runtime startup policy, session/pane lifecycle, or product contracts |
| Product/runtime/control/debug/sample host tests | `tests/OpenCodeAvalonia.*.Tests` | Product assemblies or sample runtime code |
| Shared reusable DebugHost/SampleHost integration | `src/` | `samples/OpenCodeAvalonia.SampleOrchestration` |
| Sample-only display/demo helpers | Owning sample project | Product assemblies |
| Durable policy | `docs/decisions/` | Dated plans only |
| Repeatable procedure | `docs/playbooks/` | Long examples in `AGENTS.md` |
| Repo-local C# semantic tooling for task worktrees | `tools/OpenCodeAvalonia.LspBroker` plus `docs/playbooks/csharp-lsp-broker.md` | `src/`, samples, global/user install paths, or raw one-off JSON-RPC scripts |
| Manual OpenCode provider-setup launchers | Top-level `opencode-dev-*.cmd`, package-copied launcher scripts under `scripts/`, and narrow non-product helper under `tools/` | Reusable control/provider UI, public control APIs, or sample orchestration layers |
| Current implementation truth | `docs/architecture/current-state.md` | `AGENTS.md` chronology |
| Historical execution record | `plans/` | Current authority docs |

## Docs Map

| Path | Purpose |
| --- | --- |
| `docs/reference/alpha-status-and-known-limitations.md` | Authoritative public functional-status, known-limitations, and evidence-tier matrix |
| `docs/README.md` | Agent-facing docs index, mode routes, authority hierarchy, docs-shape guidance, and first-RC guardrails |
| `docs/architecture/current-state.md` | Contributor/agent source-mechanism dashboard and current engineering gaps; not readiness evidence |
| `docs/architecture/2026-11-01-sidecar-validation-history.md` | Retained intake/QA receipts, failures and later dispositions; historical evidence, not live implementation policy |
| `docs/architecture/product-boundary.md` | Normative product-vs-sample boundary |
| `docs/architecture/repo-map.md` | This file |
| `docs/architecture/task-metadata-drop-bug.md` | Historical V1 task race evidence; current native binding is in control/transcript references |
| `docs/architecture/task-metadata-fix-golden-plan.md` | Historical V1 fix plan, not authority to restore removed owners |
| `docs/architecture/task-activity-event-model.md` | Historical V1 regression/repair and real-provider evidence; native typed Subagent receipts now own the mechanism |
| `docs/architecture/upstream-opencode-investigation.md` | Upstream seam and UI-surface research record, with historical notes where later fork seams supersede early findings |
| `docs/architecture/adapter-strategy-*.md` | Historical adapter-strategy rationale from 2026-04-22; not current runtime/sidecar authority |
| `docs/architecture/*feature*.md` | Future-looking feature considerations, not shipped-feature promises |
| `docs/reference/control-contract.md` | Current native host-facing control/runtime contract and ownership boundaries |
| `docs/reference/native-api-access.md` | Opt-in native API acquisition commands, privileged envelope, profiles, process ownership and caller-controlled lifetime |
| `docs/reference/desktop-parity-seams.md` | Desktop parity seam map, including what stays HTTP/SSE runtime parity, what remains host/native shell, and why PTY terminal UI is outside the reusable control |
| `docs/reference/transcript-projection.md` | Current transcript rendering and semantic compaction projection rules |
| `docs/reference/release-readiness.md` | Current package, CI, sidecar, and release-claim posture |
| `docs/reference/compatibility-versioning.md` | Pre-release API, optional-interface, snapshot, sidecar, and package compatibility posture |
| `docs/reference/accessibility-acceptance.md` | Accessibility criteria, current evidence status, and manual-validation expectations |
| `docs/reference/website-content-and-seo-handoff.md` | Website/content strategy handoff; not product contract authority |
| `docs/decisions/` | ADRs and locked policy; `docs/decisions/README.md` routes current process/product decisions |
| `docs/playbooks/` | Operating playbooks, including docs maintenance, test selection, dispatch prompts, preflight workflow, and Codex workflow summaries |
| `docs/playbooks/agent-workflow-scripts.md` | Repo helper-script side effects, WSL workflow parameters, Windows launcher notes, and blocked-output reporting; reusable Git procedure lives in `worktree-flow` |
| `docs/playbooks/csharp-lsp-broker.md` | Write-mode task-worktree C# LSP broker usage, state/security rules, lifecycle, freshness, and validation commands |
| `docs/playbooks/windows-dump-mcp.md` | MCP session mechanics, optional SOS/Unicode debugging guidance, operator setup and transport/trust limits; not an analysis command allowlist |
| `docs/playbooks/code-style.md` | C#/.NET/Avalonia code style guidance without formatter/analyzer enforcement |
| `docs/playbooks/debug-host-live-diagnostics.md` | Debug-only loopback diagnostics usage for DebugHost |
| `docs/playbooks/ui-snapshot-vision.md` | Opt-in UI snapshot vision workflow, target catalog, artifact hygiene, and reporting rules |
| `plans/README.md` | Current plan authority index, area routing, and high-risk historical-plan warnings |

## Plan Routing

Do not use this repo map as a dated-plan catalog. The plan archive is intentionally large and historical. Current routing is:

| Need | Read |
| --- | --- |
| Current implementation/proof and remaining review | `docs/architecture/current-state.md`; older gap ledgers are historical unless explicitly promoted |
| Historical superseded route-first work-boundary proof | `plans/2026-04-28-route-first-turn-boundary-seam-plan.md` |
| First-RC docs/RID scope cleanup | `plans/2026-04-28-first-rc-docs-and-rid-scope-cleanup-plan.md` |
| Plan archive routing and historical cautions | `plans/README.md` |

## Fresh Reading Order

Use `docs/README.md` as the canonical reading-order index after reading `AGENTS.md` in full. This repo map stays focused on path wayfinding and placement.
