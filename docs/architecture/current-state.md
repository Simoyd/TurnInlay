# Current State

Last updated: 2026-05-04

This note is the shortest durable answer to "what is true right now?" Use it as a live agent dashboard, not as a changelog. Historical implementation detail belongs in dated plans under `plans/`.

## Authority Stack

When docs disagree, use this order:

1. `AGENTS.md` for workflow, write boundaries, branch/worktree rules, completion integrity, and agent operating policy.
2. `docs/decisions/` for locked product, runtime, sidecar, and process decisions; use `docs/decisions/README.md` for routing.
3. `docs/architecture/product-boundary.md` for the normative product-vs-sample and host-vs-control split.
4. This file for current implementation truth and current gaps.
5. `docs/reference/control-contract.md` for host-facing control/runtime contract details.
6. `docs/reference/transcript-projection.md` for current transcript, work-boundary, and compaction projection rules.
7. `plans/README.md` for current plan routing and historical-plan warnings.
8. Dated plans as execution evidence only, unless a current authority explicitly routes to one.

## Product Truth

- The supported product boundary is a control-first ADE framework foundation anchored by the reusable Avalonia `OpenCodeControl`.
- Product code lives under `src/`: normalized contracts in `OpenCodeAvalonia.Core`, the reusable Avalonia control in `OpenCodeAvalonia.Controls`, and the OpenCode-backed adapter/runtime in `OpenCodeAvalonia.Runtime`.
- The repo does not ship one finished canonical ADE shell, editor, browser, file viewer, or workflow doctrine.
- Host apps own shell composition, workspace identity, storage policy, auth/secrets, approval policy, surrounding tools, and cross-session navigation.
- The sample path is secondary. The landed one-control debug/proof implementation now lives at `samples/OpenCodeAvalonia.DebugHost`; the richer public sample host is promoted to pre-RC Zellij-parity host-shell work while remaining sample-owned and non-authoritative.
- `samples/OpenCodeAvalonia.SampleOrchestration` is rejected and must not be created. Common DebugHost/SampleHost runtime, session, control, lifecycle, diagnostics, persistence, or contract code belongs under `src/`; sample-shell/demo convenience stays inside sample-host projects.
- OpenCode upstream code is treated as a black-box runtime behind normalized contracts. Fork seams should be additive, generic, and merge-friendly.

See `docs/architecture/product-boundary.md` for the normative product/sample split.

## Runtime And Sidecar Truth

- The built-in runtime path is custom-sidecar-only. Official `anomalyco/opencode` binaries, old official caches, and ambient `PATH` executables are unsupported fallbacks.
- Built-in sidecar support is 1:1 version-locked to this repo's selected custom sidecar identity. The current selected identities are release `1.14.24-avalonia.20260427.1` and stamped dev `1.14.24-avalonia.dev`; `1.14.24-avalonia.*` is a custom family marker, not dynamic support for arbitrary custom sidecar suffixes or standalone OpenCode versions.
- First RC is single/current-RID only: it supports the repo-selected custom sidecar supplied through the app-local or override path for the host's current RID, preserves RID-aware resolver/provenance seams for future multi-RID packaging, and does not publish, download, bundle, validate, or claim a complete multi-RID sidecar matrix. Local `Risk=RuntimeSidecar` proof uses that app-local or override custom sidecar path and now fails when `OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT` is missing or invalid instead of treating the missing artifact as a pass.
- Shared app/process sidecar leasing is implemented for the built-in path: when `ServerEndpoint` is null, compatible `OpenCodeRuntimeSession` instances acquire internal reference-counted leases keyed by launch options, selected sidecar identity, expected fork commit, and a private launch-environment fingerprint instead of each owning a sidecar process. Workspace path is no longer part of process lease identity; per-workspace lease state still owns reference counts and bootstrap caches, and normal runtime HTTP requests keep `x-opencode-directory` scoping. Built-in launched sidecars are loopback-only (`127.0.0.1`, `localhost`, or `::1`) and use per-process generated internal Basic auth carried by built-in HTTP requests and the manager-owned `/global/event` hub. Built-in managed sessions subscribe to an internal manager-owned `/global/event` hub for that lease key/process; `ServerEndpoint` remains an advanced host-owned external-server path with URI-shape validation only and bypasses the shared manager.
- `dotnet run --project samples/OpenCodeAvalonia.DebugHost` is the one-step development smoke loop. In Debug builds it can initialize/verify `upstream/opencode`, build or refresh the current-RID dev sidecar, cache it under ignored `artifacts/opencode-sidecars/dev/`, copy it into `runtimes/<rid>/native`, and write provenance stamps.
- Upstream source changes that product runtime code depends on still require runnable proof against the repo-selected custom sidecar. A submodule gitlink alone is not runtime availability proof, but proof is not a dynamic sidecar-version negotiation problem: changing the sidecar version/gitlink/source lineage requires reevaluating affected route/event truth as part of that change.
- The parent repo currently records `upstream/opencode` on the additive `/turns` route lineage, including the generic `GET /session/{sessionID}/turns` route and the overflow replay classification correction needed for deterministic compaction-collapse facts.

## Agent Workflow Truth

- Nontrivial write or durable handoff work units must record missing manual decisions/resources and any bypass/fallback behavior in the active plan's `Manual Blocker And Bypass Ledger`; clean completion requires that ledger to be clear or explicitly resolved.
- Read-only investigations and reviews do not require task-worktree, plan-file, docs-update, commit, or mutation mechanics; they must stay non-mutating and report stale docs or recommended edits unless the user explicitly asks for implementation.
- Routine agent workflow operations are script-backed: task worktree creation, local task commits, `upstream/opencode` publication/reachability checks, full merge-to-`origin/dev` closeout, and strict fast-path prepared-branch closeout should use the `scripts/agent-*.ps1` entrypoints and `docs/playbooks/agent-workflow-scripts.md` unless a script blocker is being fixed or reported.
- Foundational workflow-policy changes require `2` to `3` read-only `gpt-5.5`/`xhigh` investigate lanes before implementation unless the user explicitly scopes a smaller emergency fix.
- User shorthand such as `xhigh agent` or `xhigh review lane` means a read-only `investigate` subagent by default, with the requested `gpt-5.5`/`xhigh` intent included in the prompt when the tool does not expose explicit model/reasoning selectors.
- DayTrading, BurnWindow, and PnL-Drive are historical source inspirations already incorporated into current docs; they do not override OpenCodeAvalonia's current authority stack.

Primary decisions: `docs/decisions/README.md`, `docs/decisions/2026-04-27-custom-sidecar-only-runtime-policy.md`, `docs/decisions/2026-05-03-repo-sidecar-version-lock-policy.md`, `docs/decisions/2026-05-04-sidecar-startup-connection-security.md`, `docs/decisions/2026-04-27-one-step-dev-sidecar-workflow.md`, `docs/decisions/2026-04-27-upstream-runtime-artifact-intake-gate.md`, `docs/decisions/2026-04-28-first-rc-current-rid-sidecar-scope.md`, `docs/decisions/2026-05-03-shared-app-process-sidecar-topology.md`, `docs/decisions/2026-05-03-desktop-parity-seam-decisions.md`, `docs/decisions/2026-04-28-manual-blocker-and-bypass-ledger.md`, `docs/decisions/2026-04-28-manual-qa-acceptance-checkpoints.md`, `docs/decisions/2026-04-28-agent-workflow-scripts.md`, `docs/decisions/2026-04-30-agent-baseline-policy-tweaks.md`, and `docs/decisions/2026-05-01-philosophy-and-agent-workflow-hardening.md`.

## Implemented Capabilities

- `OpenCodeAvalonia.sln` includes product, sample, and test projects for the first-wave control/runtime foundation.
- `OpenCodeControl` is an embeddable `UserControl` with black-box startup/reset/shutdown lifecycle, transcript, composer, status, cancellation, approvals, questions, diagnostics, markdown, dense reasoning disclosure with copy, compaction markers, read-only compaction recall, completed-turn agent/model footers, message actions, copy/open affordances, and external-open requests.
- The built-in runtime uses HTTP plus SSE, lazy upstream session creation, existing-session attach, local autosave recovery, bounded snapshot import/export, active-run polling fallback, model/variant/agent/command/file capability metadata, custom sidecar resolution, automatic shared sidecar leasing, manager-owned global event fanout for managed leases, workspace-scoped bootstrap facts for `/provider`, `/agent`, and `/command`, and normalized route-backed session catalog/navigation facts. Managed lease entries share one compatible process while each workspace keeps its own bootstrap cache and each session keeps its own active-session overlays such as runtime actions, todos, child-session rows, route states, transcript, approvals, and questions. Managed sessions use one `/global/event` stream per lease key/process, unwrap `{ directory, payload }`, dispatch by normalized envelope `directory` plus `payload.properties.sessionID`, treat `server.connected` as reconciliation, treat heartbeat as liveness only, raise catalog invalidation for same-directory session-created/updated/deleted events after catalog support is proven even when no active session exists, and fail closed instead of falling back to per-session `/event` when the global stream is missing or incompatible. Route-backed session catalog/get/children results with explicit non-matching workspace metadata are filtered out, approval/question replies only post for currently pending active-session request ids, and cancellation posts only to the active session route. `OpenCodeRuntimeSessionRunner` is now the reusable runtime-owned lifetime wrapper for one session: it starts through the same runtime startup path, exposes the owned session for existing control attachment, supports detach/attach hidden observation without disposing, raises minimal de-duplicated hidden notifications, and releases the session/lease only on runner disposal. Advanced `ServerEndpoint`, direct injected `HttpClient`, and non-managed internal test paths retain per-session bootstrap/event behavior and list catalog data only on explicit route calls. Direct child-session listing fails closed when `/session/{id}/children` is missing, while active transcript refresh keeps transcript-discovered child references.
- Desktop parity posture is now explicit: keep parity at the HTTP/SSE runtime route seam and shared sidecar topology, do not port Tauri/Electron native IPC, and keep PTY terminal/WebSocket UI outside the reusable control boundary. First-release parity scope is the reusable operator control/runtime foundation: custom current-RID sidecar truth, shared sidecar readiness when multi-control support is claimed, manager-owned event fanout, one-active-session lifecycle, session/subagent navigation facts, approvals/questions/permissions, tool/action visibility, current composer affordances, provider/account pass-through audit, snapshot truth, and fail-closed validation. Details live in `docs/reference/desktop-parity-seams.md` and `plans/2026-05-03-first-release-desktop-parity-scope-plan.md`.
- The composer supports structured prompt submissions, file/image attachments, `@` file/subagent mentions, runtime `/` commands, control-local slash built-ins including `/new`, and one-shot runtime-owned `!` shell commands without becoming an embedded terminal; runtime slash command affordances fail closed when current `GET /command` discovery is unsupported, unknown, malformed, transiently unavailable, a command is absent/disabled, or an imported snapshot contains stale command capability rows for the current artifact.
- Runtime-backed session actions such as compact, summarize, undo/redo, fork, share, and unshare are recomputed from current session facts and existing session/action state, not imported action rows, and execute through normalized runtime-action contracts rather than upstream app-shell code; direct action execution rejects missing or disabled current actions before posting runtime routes and fails closed with refresh on execution errors.
- Transcript projection uses one normalized message as one compact plain-rail group with dense tool rows, optional descriptor-backed tool display hints, bounded render caches, stable scroll anchoring, bottom-follow behavior, and route-backed work-span/compaction projection only when authoritative facts are available. Detailed rendering and compaction rules live in `docs/reference/transcript-projection.md`.
- Visible generated context uses `AppendVisibleContextAsync` and the OpenCode message route with `noReply = true`; it appends real visible history, leaves the composer alone, does not submit a prompt, and does not fabricate diagnostics or compaction facts. The built-in runtime starts with visible-context support unknown/hidden and latches route support only from actual success or `404` unsupported responses.
- Provider-only `StageContextAsync`, host-provided `Session`, base/optional session interfaces, and direct `OpenCodeRuntimeSession` construction remain advanced `EditorBrowsable(Advanced)` escape hatches, not the normal sample/debug context path.
- The landed DebugHost demonstrates one embedded control, host-owned workspace/storage/configuration, delegated external opens, optional approval/question bridge routing, host-owned child-session navigation proof, current-RID dev-sidecar smoke startup, and an opt-in debug-only local HTTP diagnostics surface for live transcript/runtime/control inspection.

Contract detail lives in `docs/reference/control-contract.md`; transcript projection detail lives in `docs/reference/transcript-projection.md`.

## Current Gaps

- Remaining route-first seams are incomplete: an upstream/current-sidecar source for tool display descriptors remains a current gap. Composer route-first polish is now classified more narrowly: the current C# composer resolver is acceptable for text, attachment, file/agent mention, runtime command, runtime-action alias, `/new`, and one-shot shell parity, while a generic upstream compose-resolution seam should be promoted only if richer file-range/comment/context semantics become current scope; deeper command preview/resolution is polish, not a current parity blocker. Minimal event-stream filtering/reconnect hardening is implemented as fallback-only transport behavior: it does not implement cursor replay, `Last-Event-ID`, event persistence, snapshot cursor state, route-support booleans, or sidecar support claims, and correctness continues to rely on local filtering, refresh/reconciliation, and polling fallback. OpenCodeAvalonia does not retain session-scoped event cursor replay as an owned roadmap gap; if upstream independently ships stable replay later, it should be evaluated then as a new external capability. Snapshot route-truth hardening now treats imported provider/model/agent/command/action/todo/child-session rows and route states as historical only while preserving valid local work-boundary projection facts without claiming current `/turns` support; imported preferred model/variant and restored message model metadata are not executable when current provider bootstrap has zero model rows.
- Shared sidecar leasing, manager-owned `/global/event` fanout, workspace-scoped bootstrap facts, route-backed session lifecycle/catalog/navigation facts, cross-workspace event/catalog isolation, focused WU6 approval/question/cancellation request scoping, and sidecar startup/connection security are implemented for compatible built-in startup. Full shared-topology safety still needs later parity work units for tool isolation/visibility, broader snapshot truth, provider/account pass-through audit, composer reproof, and Windows/current-RID live validation.
- The next Desktop/CLI parity implementation route is `plans/2026-05-03-first-release-parity-implementation-plan.md`, now prioritized for RC by `plans/2026-05-03-rc-prioritization-plan.md`; completed broad research synthesis is recorded in `plans/2026-05-03-rc-broad-research-synthesis-plan.md`. Work Units 1-5, the runtime session-runner foundation, the cross-workspace/WU6 isolation slice, and sidecar startup/connection security are implemented; the consolidated pre-RC order now proceeds to consolidated WU7/WU10 operator parity, WU8 snapshot/recovery truth, WU9 provider/account audit, layout-aware transcript bottom-follow, DebugHost smoke, late Zellij-parity SampleHost integration proof with host-owned tabs/layouts/runners, final polish, WU11 Windows/current-RID validation, and RC packaging/evidence.
- Route-backed compaction projection is current for authoritative `/turns` facts: deterministic compactions project separate expandable `Compacted - <summary preview>` archive rows, reveal original content through normal nested rendering, keep final outputs visible when required, hide represented runtime machinery, and fail closed to raw message groups when facts are missing, malformed, stale, or inconsistent.
- Active assistant activity wording is phase-safe and latest-activity-scoped within the current turn. Compaction wording applies only while the latest relevant turn activity is the compaction marker/summary.
- Current compaction carry-forward behavior: each non-latest compaction's real summary and replay/fallback prompt are carried into the following archive when one exists, while the latest compaction keeps its summary and replay/fallback prompt as top-level rows before optional post-compaction `Working` and final output rows.
- Release-grade sidecar distribution, multi-RID publication, package-managed acquisition, CI/release evidence, non-Windows validation, speech features, and stable API minimization are future-plan scope, not current post-route engineering work.
- Provider-overflow proof is deferred as later user/manual live compaction proof and is not required for current route-backed compaction snapshot tests.
- Accessibility remains a repo value: obvious accessibility improvements should be included when adjacent to touched UI, but formal Windows accessibility validation and evidence are deferred until after first RC.
- First-pass public API placeholder trimming and classification are now in place for the current cleanup scope: unbacked command-source, keybinding, text-range, model tool-call, staged-context mode, public collection helper, optional agent/command/child-session list placeholders, and public XAML helper/converter exposure have been removed or internalized before stable package claims. Broader API minimization remains future readiness work.
- The one-control DebugHost and richer Zellij-parity sample host are now separate roles. The DebugHost physical rename has landed at `samples/OpenCodeAvalonia.DebugHost`; the richer sample host is pre-RC sample/starter work, includes ordinary host-owned sample tabs and Zellij `swap_tiled_layout` parsing, and must not be inferred from or merged into the debug host.
- MCP diagnostics are future adapter work only; the current implemented live diagnostics transport is HTTP/copy JSON over the sample-owned provider.
- Historical-plan supersession cleanup for the six-wave cleanup/readiness lockdown scope is closed; still use `plans/README.md` before relying on old dated plans.

The current post-route gap ledger is `plans/2026-04-28-post-route-boundary-gap-check-plan.md`. The branch-specific virtualized compaction recall gap analysis is `plans/2026-04-28-virtualized-compaction-recall-gap-analysis-plan.md`.

## Validation State

- Standard validation remains `dotnet build OpenCodeAvalonia.sln` plus `dotnet test OpenCodeAvalonia.sln`, with the gated test-selection workflow in `docs/playbooks/test-selection.md` for fast and risk-targeted slow suites.
- `Risk=RuntimeSidecar` is local current-RID live artifact proof. Build the DebugHost ensure path first, point `OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT` at the resulting app-local native sidecar directory or executable, and keep dev-source launch disabled for the test run.
- The route-first `/turns` slice has recorded current-RID live custom-sidecar proof in `plans/2026-04-28-route-first-turn-boundary-seam-plan.md`.
- Product packaging/CI scaffolding exists, but GitHub CI is currently manual-only through `workflow_dispatch` and does not run on push or pull request events. Release evidence and formal accessibility evidence are not part of the current post-route plan. Current validation closure should focus on local Windows/current-RID engineering risk groups and sidecar provenance for the seams being changed.
- Docs-only cleanup should at minimum run whitespace/link/stale-wording checks. Product build/tests are not required for wording-only changes unless commands, validation policy, or contract claims change.

| Claim class | Required evidence before stronger claims |
| --- | --- |
| Docs-only routing or wording | `git diff --check`, conflict-marker/stale-wording search, and reviewed diff |
| Product code behavior | `dotnet build OpenCodeAvalonia.sln`, fast tests, and risk-targeted slow tests for touched areas |
| Runtime route/event availability | Product tests plus live proof against the repo-selected current-RID custom sidecar, or explicit fail-closed behavior for a not-yet-landed repo sidecar seam |
| Release packaging | Release build/pack evidence, package inspection, and release notes tying package/sidecar versions to unsupported behavior |
| Manual/provider/accessibility claims | Explicit manual QA acceptance checkpoint with covered and uncovered scope |

## Current Reading Order

1. `AGENTS.md`
2. `docs/README.md`
3. `docs/architecture/current-state.md`
4. `docs/architecture/product-boundary.md`
5. `docs/reference/control-contract.md`
6. `docs/reference/desktop-parity-seams.md`
7. `docs/reference/transcript-projection.md`
8. `docs/architecture/repo-map.md`
9. `docs/decisions/README.md`
10. `docs/architecture/upstream-opencode-investigation.md`
11. `plans/README.md`
