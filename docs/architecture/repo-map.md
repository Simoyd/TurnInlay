# Repo Map

This note is the short wayfinding guide for the current repository layout. It is not a plan archive; use `plans/README.md` for current and historical execution records.

This map describes path roles and test intent. It does not claim that a component works or that a test project proves product fitness. Public functional status is in `docs/reference/alpha-status-and-known-limitations.md`.

## Top-Level Layout

| Area | Purpose |
| --- | --- |
| `TurnInlay.sln` | Root solution for product, sample, and test projects |
| `AGENTS.md` | Contributor and agent boundaries for this checkout |
| `README.md` | Public front door and quick build/run path |
| `CONTRIBUTING.md` | Public clone setup, selecting checks and submitting a focused change |
| `samples/TurnInlay.DebugHost/README.md` | Single-control evaluation, startup and storage guidance |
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
| `turninlay-dev-windows.cmd` / `turninlay-dev-wsl.cmd` | Manual/operator source-dev OpenCode provider-setup launchers; side-effecting interactive TUI/CLI routes that direct-exec repo-selected custom artifacts only |
| `run.bat` / `debug.bat` | Older simple local pass-through launchers |
| `.github/copilot-instructions.md` | Thin pointer back to `AGENTS.md` |
| `docs/architecture/` | Current truth, product boundary, repo wayfinding, and explanatory architecture notes |
| `docs/decisions/` | Durable decisions and policy records |
| `docs/playbooks/` | Repeatable operating procedures, including the write-mode C# LSP broker route |
| `docs/reference/` | Host-facing contracts, release posture, compatibility, and acceptance criteria |
| `plans/` | Dated execution records and gap ledgers; see `plans/README.md` before relying on an old plan |
| `scripts/` | Test, launcher, package and privacy helpers |
| `tools/` | Repo-owned non-product console tools, including the .NET current-RID dev sidecar ensure tool, opt-in UI snapshot vision runner, manual real-provider headless smoke runner, and write-mode C# LSP broker |
| `src/` | Product code |
| `samples/` | Debug/proof and sample-host code; the DebugHost is separate from the early richer Zellij sample host |
| `tests/` | Product, sample and helper verification |
| `upstream/opencode/` | Forked OpenCode submodule used for inspection and additive generic runtime seams |
| `artifacts/` | Ignored repo-local generated sidecar/cache outputs; not a source or handoff directory |

## Project Map

| Path | Current role |
| --- | --- |
| `src/TurnInlay.Core` | Normalized contracts, message models, optional tool display descriptors, capabilities, approvals/questions, snapshots, composer/action/navigation/visible-context/compaction contracts, and session interfaces |
| `src/TurnInlay.Controls` | Reusable Avalonia `AgentSessionView`, scoped `AgentSessionView.Resources.axaml` and `AgentSessionView.Styles.axaml` dictionaries, concern-based code-behind partials (`SessionLifecycle`, `Transcript`, `Composer`, `CommandPalette`, `StartupOverlay`, `XamlHelpers`, and `SessionTypes`), view-model state plus rendering/diagnostics partials, focused internal transcript/message/detail/text/render view-item files, markdown/syntax/model-display helpers, transcript projection/key helpers, diagnostics snapshot builder/redactor helpers, black-box lifecycle, composer UX, runtime-action affordances, visible-context UX, and host-facing control events |
| `src/TurnInlay.Runtime` | Native V2 adapter, exact stamped-dev immutable launch/leasing, `/api/event` hub and native reducer, lazy session/inbox lifecycle, catalog/actions/Forms, canonical current/selected transcript read models, typed child receipts, staged/visible context, schema-3 references and `TurnInlayRuntimeSessionRunner`; root session plus `NativeActions`, `NativeChildren`, `NativeContext`, `NativeHistory` and `NativePersistence` partials |
| `samples/TurnInlay.DebugHost` | Current runnable one-control debug/proof host with host-owned configuration/navigation, delegated external opens, optional host approval/question bridge routing, visible-context helper, opt-in local HTTP diagnostics, side-by-side control/debug layout, shared sample-common managed WSL picker embedding, and Debug current-RID dev-sidecar ensure step |
| `samples/TurnInlay.SampleHostCommon` | Narrow sample-host UI support project for shared picker components and sample DTO/seam types only; it must not own session lifecycle, runtime startup policy, shell persistence/recovery, pane switching, or orchestration |
| `samples/TurnInlay.Sidecar.targets` | Shared DebugHost and Zellij SampleHost MSBuild imports for the development sidecar, managed Ubuntu distro validation and build/publish packaging. |
| `samples/TurnInlay.ZellijSampleHost` | Early richer non-packable Zellij-style sample shell with host-owned sample tabs, compact workspace bar/header toggling, workspace paths, pane overrides, sample-local `swap_tiled_layout` parsing/layout cycling, constructor-seeded pane auto-start, dynamic sample pane add with immediate startup plus hold-to-close visible pane removal for layout testing, pane chrome in the reusable control toolbar, shared sample-common managed WSL picker embedding in workspace/pane target dialogs, no sample-local built-in sidecar reset/retry after runtime startup failures, visible pane-workspace retarget affordance for not-started/startup-failed/configuration-blocked panes, separate recoverable configuration-blocked startup state, pane-scoped empty-session workspace switching for started panes, default manual-smoke shell-state persistence/recovery with opt-out/reset/custom-state switches, close-time shutdown of started/pending panes, Debug current-RID dev-sidecar ensure step, and real `AgentSessionView` instances without claiming later archive/retention/parity/provider/live-validation work |
| `tools/TurnInlay.SidecarEnsure` | Non-packable .NET console tool that replaces the normal PowerShell sidecar ensure path for sample Debug builds and Windows launchers while preserving current-RID custom sidecar provenance/cache behavior; also emits the managed Ubuntu WSL `linux-x64` package archive/manifest for explicit app-output content |
| `tools/TurnInlay.SidecarLauncher` | Package/dev native-client and opt-in API connection helper; borrows a matching enabled profile owner or starts a verified foreground owner, and exposes explicit stdin-scoped native HTTP/SSE/RPC access without returning runnable resolved paths to scripts |
| `tools/TurnInlay.UiSnapshots` | Non-packable UI snapshot vision runner that uses tool-local sanitized fixtures, Avalonia.Headless, Skia rendered-frame capture, manifest output, and a self-contained gallery under ignored `.ui-snapshots/` for opt-in visual review |
| `tools/TurnInlay.LiveSmoke` | Non-packable manual real-provider observation runner that requires one explicit prompt, copies propagated source-dev config/auth into an ignored run-local environment, verifies an exact live agent/model/variant catalog selection, submits once through the repo-selected custom sidecar, captures periodic real-control Avalonia.Headless frames plus bounded redacted runtime/task/child-state evidence, and never treats response content or model behavior as acceptance criteria |
| `tools/TurnInlay.LspBroker` | Non-packable repo-local C# LSP broker for write-mode task-worktree semantic queries through a loopback/token worker keyed by canonical root, solution, and resolved `csharp-ls` identity |
| `tools/TurnInlay.DumpMcp` | Standalone generic CDB direct-path/concurrent-session transport, idle cache/refresh, private results and operator-owned transport checks; no operation catalogue, import prerequisite, tool pin or private installation |
| `tests/TurnInlay.DumpMcp.Tests` | Deterministic HTTP MCP, boundary/grammar, raw paging/retention, import/inbox, jobs and native Linux child-fixture tests; not Windows analyzer/Job Object proof |
| `tests/TurnInlay.Core.Tests` | Contract and model tests |
| `tests/TurnInlay.Controls.Tests` | Headless control, transcript, composer, lifecycle, and UI projection tests; `AgentSessionViewTests` is split into focused partial files with shared fixtures/helpers |
| `tests/TurnInlay.Controls.Shaping.Tests` | Isolated Avalonia.Headless + Skia proof split between package-controlled real Inter shaping for objective/default-ignorable/distinct-typeface/BiDi integration and a deterministic real `ShapedBuffer`/`ShapedTextRun` multi-character cluster formatted by Avalonia and consumed by production collapse, without replacing the canonical Controls test host backend |
| `tests/TurnInlay.Runtime.Tests` | Canonical native V2 reducer/transport/session/tool-fact and selected-artifact regressions, retained identity/provisioning/security and generic infrastructure suites; no separate Native test project. Current proof is in current-state; bounded A–H history is in the linked evidence record. |
| `tests/TurnInlay.DebugHost.Tests` | Debug-host composition, configuration, external-open, visible-context, autosave, host-owned navigation, layout/accessibility metadata, and debug diagnostics tests |
| `tests/TurnInlay.ZellijSampleHost.Tests` | Headless parser, layout-engine, settings, sample-shell composition, default seeded startup with test lifecycle delegates, default shell-state persistence/recovery/quarantine/reset/no-state proof, close-shutdown, managed WSL picker/retarget proof, and pending-operation button proof for the early Zellij sample host without launching or provisioning the sidecar |
| `tests/TurnInlay.LspBroker.Tests` | Fast unit/fake-server-style tests for broker path guards, command parsing, state identity, loopback/token security, JSON-RPC framing, LSP initialize payloads, server-request policy, document sync, and output formatting |
| `tests/TurnInlay.LiveSmoke.Tests` | Deterministic no-provider tests for Live Smoke option bounds, required prompt parsing, exact target fail-closed checks, operational completion rules, and private run-local profile copying |

Rejected/not-present paths: `samples/TurnInlay.SampleHost`, `samples/TurnInlay.SampleOrchestration`, `tests/TurnInlay.SampleHost.Tests`, and `tests/TurnInlay.SampleOrchestration.Tests` are not current projects or path-map entries. Do not recreate the old `SampleHost` path, and do not create sample orchestration from historical canonical-layout plans or future sample-host work. Common runtime/session/control integration belongs under `src/`, not a layered sample project. Narrow shared sample UI helpers may live under `samples/TurnInlay.SampleHostCommon` only when they remain lifecycle-neutral picker/demo support.

## Placement Table

| If changing or adding | Put it here | Do not put it here |
| --- | --- | --- |
| Public normalized contracts and host-facing DTOs | `src/TurnInlay.Core` | Samples or raw upstream-specific UI code |
| Reusable Avalonia control UI | `src/TurnInlay.Controls` | Sample shell projects |
| Runtime startup, sidecar, session, HTTP/SSE, snapshots, catalog integration | `src/TurnInlay.Runtime` | Sample orchestration or sample-only managers |
| One-control smoke/debug behavior | `samples/TurnInlay.DebugHost` | Product assemblies unless reusable |
| Zellij-style host-owned layout sample behavior | `samples/TurnInlay.ZellijSampleHost` | `AgentSessionView` or product contracts |
| Shared sample-host picker/demo UI support | `samples/TurnInlay.SampleHostCommon` | sample orchestration, runtime startup policy, session/pane lifecycle, or product contracts |
| Product/runtime/control/debug/sample host tests | `tests/TurnInlay.*.Tests` | Product assemblies or sample runtime code |
| Shared reusable DebugHost/SampleHost integration | `src/` | `samples/TurnInlay.SampleOrchestration` |
| Sample-only display/demo helpers | Owning sample project | Product assemblies |
| Durable policy | `docs/decisions/` | Dated plans only |
| Repeatable procedure | `docs/playbooks/` | Long examples in `AGENTS.md` |
| Repo-local C# semantic tooling for task worktrees | `tools/TurnInlay.LspBroker` plus `docs/playbooks/csharp-lsp-broker.md` | `src/`, samples, global/user install paths, or raw one-off JSON-RPC scripts |
| Manual OpenCode provider-setup launchers | Top-level `turninlay-dev-*.cmd`, package-copied launcher scripts under `scripts/`, and narrow non-product helper under `tools/` | Reusable control/provider UI, public control APIs, or sample orchestration layers |
| Current implementation truth | `docs/architecture/current-state.md` | `AGENTS.md` chronology |
| Historical execution record | `plans/` | Current authority docs |
