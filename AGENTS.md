# AGENTS.md

## Mission

This repository builds OpenCodeAvalonia: a control-first Avalonia/.NET framework foundation for embedding OpenCode-backed AI sessions in host-owned ADEs and internal developer tools.

The supported product boundary is the reusable control/runtime/contracts foundation under `src/`. The DebugHost and Zellij SampleHost under `samples/` are starter/proof paths, not the canonical product shell. Host apps own shell layout, workspace identity, storage policy, auth/secrets, approval policy, surrounding tools, and business-specific workflow.

## Critical Non-Negotiables

- OpenCodeAvalonia is the current authority for this repo. DayTrading, BurnWindow, and PnL-Drive are historical inspirations, not live policy authorities.
- Read this file in full before substantive work and reread it in full after every compact, compaction, resume, or context loss.
- Before substantive work, load and follow the `worktree-flow` skill for protected-root, exclusive task-worktree, task-branch commit, integration, cleanup, and agent handoff principles. This file and current repo docs own the repository-specific local-`dev_local` route.
- Normal write work is WSL-first: use an exclusive task worktree under `$HOME/source/repos/worktrees`, branched from the current local `dev_local`, and never edit the protected root for feature/fix work.
- The protected WSL root is `$HOME/source/repos/OpenCodeAvalonia` and should stay on local `dev_local`.
- **No agent Internet mutation:** ordinary agents may read/fetch Internet remotes and may fetch/push only the exact canonical filesystem `local` upstream authority through guarded helpers. They must not push or mutate Internet refs/tags/releases/APIs or invoke implicit publication. Internet publication/recovery is separate operator-owned work.
- **Parent privacy guard:** keep the [automatic Git checks](docs/playbooks/agent-workflow-scripts.md#parent-privacy-checks) active. Use `$HOME` or neutral examples instead of personal paths, hashed aliases instead of raw execution IDs, and private operator configuration for machine endpoints. Check the exact outgoing history, not just the final tree. Never merge private source history into a sanitized publication candidate.
- The old Windows checkout path and its `/mnt/c/...` view are not a supported active dev workspace for this environment. Do not touch them for normal repo work.
- The task branch commit is the durable handoff. Do not leave completed write work only in a worktree directory.
- **Parallel worker consolidation:** parallel implementation remains allowed and requires isolated writers. Before finishing the prompt that used workers, the coordinator must integrate their required commits into one retained task branch/worktree, preserve relevant evidence, validate the integrated candidate for its phase, and remove its own terminal worker branches/worktrees with the guarded `--into-task` cleanup route. The user's standing request authorizes this worker-only cleanup; do not defer it until a push or `dev_local` closeout. Unsafe/unknown state blocks only the affected cleanup and must be reported. Never remove the retained task, another task's workspace, or the permanent upstream authority. See `docs/decisions/2026-11-15-worker-worktree-consolidation.md`.
- **Upstream local-completion override:** In this repo, generic workflow or commit-preflight wording that flags a local-only/unpublished submodule gitlink is a remote integration guard, not a local implementation or local commit guard. Inside the retained assigned task worktree, a clean local `upstream/opencode` commit plus local parent candidate recording that gitlink is required for SidecarEnsure and final validation. Direct build/QA completes the entire local unit—upstream source, parent integration, tests/docs, required current-RID sidecar proof, validation, and local handoff commits—without publishing. Coordinated source-stage handoff follows the phase rule below; an upstream-only commit is not a complete foundation. Do not stop, wait, or report `Blocked`/`Incomplete` merely because no push was requested, the upstream commit is not remote-reachable, or publication credentials are unavailable.
- Mutation scope is this repo's authorized checkout, the assigned task worktree and its authorized submodules, plus this task's terminal worker lifecycle operations through the guarded consolidation route. Other workspaces and external data remain outside the write boundary.
- Read-only investigation means no mutation: do not fetch, build, test, restore packages, initialize submodules, create worktrees, write plans, edit docs, stage, commit, push, merge, or clean up.
- Clean completion wording is allowed only after requested scope, docs, validation, ledger state, and local handoff are honestly satisfied.

## WSL Is A Known Execution Boundary

- The agent runtime metadata already identifies the platform and working directory. When it reports Linux and this repo is under the declared `$HOME/source/repos/...` WSL paths, treat the session as WSL immediately. Do not run platform-detection probes to rediscover that fact.
- A WSL agent executes WSL-native Linux processes only. Never invoke Windows interoperability executables from WSL, including `powershell.exe`, `pwsh.exe`, `cmd.exe`, Windows `git.exe`/`dotnet.exe`, or any other `.exe` route.
- Do not map the WSL checkout to a UNC path or Windows drive, inspect Windows PATH/registry/install locations, create Windows command wrappers, alter environment variables to make Windows tools start, or dispatch Windows-hosted CI. Windows CI checkpoints are operator-owned in a separate context.
- A native Linux tool already installed inside WSL, including native `pwsh` if it exists, is distinct from Windows interop and may be used only when the task and repo route require it. Do not install missing tooling from the WSL agent context; a separately requested machine-level installation is an operator handoff outside the repo task. If a required WSL-native tool is absent, report validation as `blocked` or `not run`; do not fall back to Windows.
- Windows launch, lifecycle, packaging, or UI routes are operator-owned and must run from a separate Windows-native human context. A request made in the current WSL agent context does not authorize WSL-to-Windows interop; hand the route back to the operator instead.
- Do not experiment with a prohibited Windows route. Failed interop attempts can create garbage files or caches in the checkout and are themselves a workflow failure, not useful validation evidence.
- Narrow offline-dump exception: authorized authenticated MCP calls to the user-started Windows DumpMcp server may supply an existing, task-relevant Windows-local path to a completed operator-owned dump and manage independent offline CDB/SOS sessions. This permits neither filesystem discovery nor generic Windows file access, arbitrary process/shell execution, live capture/attach, remote administration, Windows executable interop, server startup, or changes to external profiles/secrets. One-time protected pairing/profile registration still needs explicit scoped approval. See `docs/playbooks/windows-dump-mcp.md` for MCP mechanics and optional debugging guidance; all other WSL restrictions above remain unchanged.

## Repo-Specific Workflow Facts

| Item | Value |
| --- | --- |
| Reusable workflow procedure | `worktree-flow` skill |
| Worktree allocation model | `worktreeAllocationModel: dynamic-task-worktrees` |
| Protected root | `$HOME/source/repos/OpenCodeAvalonia` |
| Protected root branch | local `dev_local` |
| Protected-root integration | After explicit local closeout authority, `scripts/agent-closeout-dev-local.sh` fast-forwards the clean protected root on `dev_local` to a contained/ancestor-safe task tip; divergence is prepared as a real two-parent merge in the task worktree first |
| Task worktree parent | `$HOME/source/repos/worktrees` |
| Integration authority | local `dev_local` with no upstream |
| Permanent upstream authority | Canonical bare `<worktree-parent>/OpenCodeAvalonia-upstream-opencode.git`, with sole `refs/heads/dev_local`, no remotes, and no task allocation/cleanup role |
| Task branch naming | short `ai/<slug>` |
| Normal handoff | one retained local task branch/worktree after phase-appropriate validation; integrated terminal worker allocations are cleaned during the same prompt |
| Worker cleanup before closeout | From the retained task, `scripts/agent-cleanup-task-worktree.sh --into-task <retained-root> <ai/retained-branch> <worker-root> <ai/worker-branch>` uses retained-task parent containment without advancing `dev_local`; upstream/artifact/operation guards remain mandatory |
| Upstream local implementation | finish and locally commit the complete upstream-plus-parent unit from the retained assigned worktree; local-only gitlink state is valid and required for exact-gitlink build/test, and publication authorization/reachability is not a local-phase prerequisite or blocker |
| Bare `push it` after this agent created a task commit | validate first, then run the explicitly authorized local closeout to `dev_local`; under the shared lock, fixed 600-second artifact/operation readiness must pass immediately before the first local fetch; Internet/network push and implicit publication are prohibited, while guarded exact-filesystem `local` upstream integration is part of that authorized local closeout |
| Successful-closeout artifact cleanup | after local `dev_local` containment is proven, one fixed 900-second foreground worker reruns readiness, validates/deletes only admitted Live Smoke and literal known owners, and checked-rescans before submodule deinit or worktree removal; unknowns and failures retain task lifecycle state |
| Initialized-submodule cleanup | Require parent/root readiness plus permanent-upstream `dev_local` containment of final/outgoing gitlinks, initialized HEAD, and every local upstream branch before task-only deinitialization/removal; restore and verify protected-root registration/alignment from exact filesystem `local` after removal outcomes; preserve unrelated registrations and never run ordinary global prune |
| Windows app smoke from WSL checkout | Operator-owned Windows-native route only; a WSL agent never invokes it through Windows interop, even when Windows validation is requested in the WSL thread |

When generic workflow procedure is needed, use the `worktree-flow` skill instead of copying rules into this file. Keep repo docs focused on OpenCodeAvalonia-specific facts, validation commands, product boundaries, helper-script caveats, and current implementation truth.

## First 60 Seconds

1. Read this full file, then load `worktree-flow` before substantive repo work.
2. Accept the platform from the supplied agent runtime metadata. In this repo's Linux `$HOME/source/repos/...` context, apply the WSL-native-only boundary above without running detection or Windows-tool probes.
3. Decide the mode before acting:
   - **Read-only review/investigation:** inspect files and read-only Git state only; do not mutate anything.
   - **Write or durable handoff work:** use the assigned exclusive WSL task worktree under `$HOME/source/repos/worktrees`, created from local `dev_local` when the task has none; a sequential owner reuses it after terminal/quiescent transfer and preflight.
   - **Worker consolidation:** finish merging and guarded cleanup of this prompt's own terminal workers into the retained task before handoff; this is not `dev_local` closeout or publication.
   - **Local closeout:** only after explicit authorization or a bare `push it` after this agent created a task-branch commit; validate, then use the guarded local `dev_local` fast-forward route. Remote publication/recovery remains operator-owned.
4. Verify location before edits and after any context loss:
   ```bash
   git rev-parse --show-toplevel
   git branch --show-current
   git status --short
   ```
5. If currently in the protected root and normal write work is requested, stop and move to the assigned task worktree or create one through the `worktree-flow` procedure.
6. For authorized implementation, use a lightweight scope/acceptance checklist and proceed in `build`; read any designated plan in full. Follow the planning/evidence rule below rather than creating a formal plan because of task size or category.
7. For upstream source work, record the upstream commit in a local parent candidate and connect all required parent consumers. Direct build/QA then finishes tests/docs, required sidecar proof, final validation, and the local parent handoff; a coordinated source pass transfers its complete foundation and required QA starting issues under the phase rule below. Treat publication as not requested—not blocked—until the user authorizes it.
8. After this workflow change is locally integrated, the operator activates the permanent authority from the clean protected root with `bash scripts/agent-bootstrap-local-upstream.sh $HOME/source/repos/worktrees`. Do not create that real authority from a task worktree or QA fixture.
9. Bare `push it` after a task commit means validated upstream-local integration first, parent-local integration second, protected-root alignment, and dual-containment cleanup with no Internet mutation. Later human publication remains upstream first and parent second.

## Common Agent Routes

| Situation | Route | Notes |
| --- | --- | --- |
| Read-only investigation | Read files and read-only Git state from an authorized checkout | No fetch/build/test/restore/submodule/worktree/plan/docs mutation. |
| Start WSL write work | Use `scripts/agent-start-task-worktree.sh` with this repo's WSL root, worktree parent, local `dev_local`, and `ai/<slug>` branch naming | Requires the initialized root submodule and permanent authority, then initializes the exact gitlink offline and leaves the submodule detached with GitHub `origin` plus canonical filesystem `local`. |
| Verify task worktree | `git rev-parse --show-toplevel`; `git branch --show-current`; `git status --short` | Run inside the assigned task worktree. |
| Commit task work | Native `git add`/`git commit` after status/diff/secret/conflict/validation review, or a validated repo helper when available for the current environment | Do not commit unrelated changes, secrets, generated noise, unresolved conflicts, or out-of-scope files. |
| Finish parallel workers | Merge into the retained task with preserved history, validate for the active phase, then use `agent-cleanup-task-worktree.sh --into-task` for each terminal worker | Standing worker-cleanup authority does not authorize primary-task cleanup, root integration, Internet mutation, or deleting unknown evidence. |
| Upstream submodule work | Use the assigned parent task worktree and its initialized `upstream/opencode` only | Commit clean upstream work on a short hyphenated branch satisfying upstream `AGENTS.md`, record it in a local parent candidate, and finish the complete parent unit without Internet publication. Source proof is not sidecar artifact proof. |
| C# task-worktree LSP broker | Write-mode only: use `tools/OpenCodeAvalonia.LspBroker` from the assigned task worktree; `ensure` may start a loopback worker and query commands must not auto-start | State/logs stay under ignored `artifacts/oca-lsp/`; see `docs/playbooks/csharp-lsp-broker.md`. |
| Windows app smoke | Operator-owned Windows-native context only. A WSL agent must not run `run-windows.cmd`, `debug-windows.cmd`, Windows `dotnet`, or any equivalent route through interop. | If requested from WSL, report the operator handoff as `not run` or `blocked`; do not probe or attempt the Windows route. |
| Fast test suite | `bash scripts/run-fast-tests.sh` | Write-mode validation only; runs the canonical `Speed!=Slow` solution selection with a whole-route watchdog, renewed per-xUnit-test deadline, and hang dumps disabled. |
| Sidecar-aware slow suite | `bash scripts/run-slow-tests-with-sidecar.sh` | Write-mode validation only; builds DebugHost without launching it, provisions/verifies the current portable artifact-RID app-local sidecar, and then runs `Speed=Slow`. |
| Risk-targeted slow tests | `bash scripts/run-slow-tests-with-sidecar.sh --filter "Risk=<area>"` | Run the matching slow risk group or exact slow test when touched code can affect it; see the Windows lifecycle exception in `docs/playbooks/test-selection.md`. |
| Docs-only validation | `git diff --check`, conflict-marker scan, targeted stale-wording scans | Use `docs/playbooks/docs-maintenance.md`; product tests are not required when product/build/runtime/contracts are untouched. |

Detailed script side effects live in `docs/playbooks/agent-workflow-scripts.md`; test selection lives in `docs/playbooks/test-selection.md`; docs validation lives in `docs/playbooks/docs-maintenance.md`.

## Validation Quick Reference

- Read-only investigations do not run build, test, restore, sidecar setup, submodule init, fetch, or worktree-creation commands.
- Docs-only writes use `docs/playbooks/docs-maintenance.md`. Semantic workflow-policy docs also need the foundational review gate and agreement checks. Product tests are `not applicable` only when product code/contracts/build/test/runtime behavior are untouched.
- Final direct-build/QA code acceptance builds when appropriate, runs `bash scripts/run-fast-tests.sh`, reruns failed tests by exact name after fixing, and runs every matching `Risk=<area>` slow group or exact slow test. Provisional coordinated source commits carry unrun QA forward explicitly; they are not final acceptance.
- Run slow risk groups, exact slow tests, and the all-slow suite through `bash scripts/run-slow-tests-with-sidecar.sh` so the current portable artifact-RID DebugHost app-local sidecar artifact is provisioned and `OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT` is set. `Risk=RuntimeWslLifecycle` remains operator-owned in a separate Windows-native context and is `not run` from a WSL agent.
- Runtime route/event/sidecar claims require live proof against the repo-selected current-RID custom sidecar path, or explicit capability-gated/fail-closed behavior. Fake servers and source tests are supplemental only.
- Interactive app/UI launch remains side-effecting and is not routine validation. A WSL agent may run a WSL-native app command only when the user explicitly authorizes that exact launch; that authorization never permits Windows interop. Windows validation is manual/operator-owned in a separate Windows-native context; report it as `not run` or `blocked on operator validation` rather than probing Windows tools or opening windows.
- Report validation exactly as `passed`, `failed`, `timed out`, `not run`, `blocked`, or `not applicable`. Do not imply skipped validation passed.

## Boundary Quick Reference

- Product code belongs under `src/`; sample and starter code belongs under `samples/`; tests belong under `tests/`; durable docs belong under `docs/`; dated implementation records belong under `plans/`.
- The supported product is the reusable control/runtime/contracts foundation, not a finished ADE shell, editor, browser, file viewer, terminal, provider-settings app, or canonical workflow.
- Host apps own shell layout, workflow doctrine, workspace identity, storage/retention policy, auth/secrets, approvals policy, provider/account UX, surrounding editors/browsers/viewers/terminals, and business-specific behavior.
- `OpenCodeControl` owns presentation, interaction, transcript rendering, status, and operator affordances for one active session. Runtime owns normalized sidecar/session mechanics behind contracts.
- `samples/OpenCodeAvalonia.SampleOrchestration`, matching tests, or equivalent sample orchestration layers are rejected. Reusable DebugHost/SampleHost integration belongs under `src/`; sample-shell/demo convenience stays inside the owning sample project.
- Managed built-in connection details remain private by default. The explicitly authorized opt-in native API attachment boundary in `docs/decisions/2026-11-02-opt-in-native-api-attachment.md` permits trusted local clients to obtain an authenticated connection; it does not permit arbitrary sidecar negotiation, official/ambient built-in sidecars, diagnostic secret disclosure, or fake capability/product behavior.

## Project Structure Cheat Sheet

Use `docs/architecture/repo-map.md` for current path wayfinding.

| Path | Role |
| --- | --- |
| `src/OpenCodeAvalonia.Core` | Host-facing contracts, DTOs, normalized session/message/capability models. |
| `src/OpenCodeAvalonia.Controls` | Reusable Avalonia `OpenCodeControl` and control-owned UI behavior. |
| `src/OpenCodeAvalonia.Runtime` | OpenCode-backed runtime adapter, selected sidecar startup, HTTP/SSE, snapshots, catalog/session mechanics. |
| `samples/OpenCodeAvalonia.DebugHost` | One-control debug/proof host. |
| `samples/OpenCodeAvalonia.ZellijSampleHost` | Host-owned Zellij-style sample shell; non-authoritative product example. |
| `tests/OpenCodeAvalonia.*.Tests` | Product, runtime, control, debug-host, and sample-host verification. |
| `docs/architecture/current-state.md` | Short live implementation truth. |
| `docs/decisions/` | Durable decisions and locked policy records. |
| `docs/playbooks/` | Repeatable procedures, command routes, test selection, docs maintenance, and style guidance. |
| `tools/OpenCodeAvalonia.LspBroker` | Repo-local non-product C# LSP broker for write-mode task-worktree semantic queries. |
| `plans/` | Dated execution records, active work ledgers, gap ledgers, and historical evidence. |

## Current Repo Truth

- Current implementation truth lives in `docs/architecture/current-state.md`; current plan routing and historical-plan hazards live in `plans/README.md`; durable decisions route through `docs/decisions/README.md`.
- The product boundary is a control-first ADE framework foundation: reusable contracts/runtime/control under `src/`, DebugHost and Zellij SampleHost under `samples/`, and no `SampleOrchestration`.
- Built-in runtime support is custom-sidecar-only, 1:1 repo-selected-version-locked, and first-RC current-RID only. Official sidecars, old caches, ambient `PATH`, arbitrary custom suffixes, dynamic sidecar negotiation, and multi-RID first-RC claims are rejected.
- Native OpenCode V2 is implemented for the selected `2.5.1-avalonia.dev` custom sidecar: `/api/session`, manager-owned `/api/event`, canonical native transcript read models and schema-3 body-free references. `docs/decisions/2026-11-01-native-v2-clean-break.md` retires V1-only/Candidate B protocol restrictions; do not restore a hybrid, compatibility server, old snapshot reader or legacy-session migration. Existing private V2 data stays native; old external data remains untouched. Preserve security/host/control/publication boundaries. Current proof and platform limits live in `docs/architecture/current-state.md`; detailed failures/receipts live in its linked validation history, not a growing instruction diary.
- Zellij SampleHost status: the early host-owned shell proof is landed, but it is not final Zellij parity. Sample-local default shell-state persistence/recovery is implemented for no-argument/manual-smoke runs with exact persisted pane/session bindings only; archive/reopen, route-backed orphan recovery beyond exact bindings, destructive delete/kill/retention, provider/account UI, host tool mediation, final fork/select-turn parity, WU11 validation, and other non-default/later-RC recovery work remain with their owning later RC work units. Current parallel-friendly work may polish visuals and fix minor sample-local layout behavior under `samples/OpenCodeAvalonia.ZellijSampleHost` and matching tests. If a polish task exposes a reusable runtime/control gap, fix it under `src/` or fail closed; do not hide it with sample-only runtime workarounds.
- Agent-only docs keep `AGENTS.md` as the compact operating contract, `worktree-flow` as reusable Git workflow procedure, `docs/playbooks/` as detailed repo-specific procedure, `docs/architecture/current-state.md` as current truth, and `plans/README.md` as historical routing.
- Clean upstream work closes through one permanent bare authority: guarded closeout contains every outgoing gitlink in upstream `dev_local` before parent `dev_local`, and cleanup proves both repositories independently. Initialized submodules keep manual GitHub `origin` plus exact filesystem `local`; ordinary helpers mutate only `local` and never an Internet destination.
- Authorized closeout and cleanup share one fail-closed artifact/operation readiness owner. Standalone `--cleanup-preflight` and automatic closeout use the same fixed 600-second non-deleting worker before local fetch/ref/root/provenance mutation; post-containment cleanup uses one fixed 900-second foreground readiness/delete/rescan worker before deinit/removal, with no timeout override or retry. Unknown output is deterministic and bounded by scope/status/lexical-parent groups rather than granting deletion authority.

## Repo-Owned API Compatibility Posture

Apply the shared primary-agent current-scope/public-contract guidance with these OpenCodeAvalonia-specific interpretations; this section narrows repo-owned preview posture without overriding higher-priority instructions.

- OpenCodeAvalonia is pre-first-RC/preview-stage. Public control/runtime/contracts APIs owned solely by this repo are not compatibility-locked unless a current repo decision, active plan, or explicit human instruction says otherwise.
- Do not preserve repo-owned API shape merely because it exists today. Design and implement the smallest correct current-scope change from current requirements, current tests, audited callers, active repo policy, and explicit user instructions. If repo-owned API shape or behavior changes, update relevant callers/docs/tests and mention it in the summary; do not stop and ask solely because a repo-owned preview API changed.
- Historical plans, future RC ideas, maybe-someday compatibility, speculative host consumers, and unknown future adopters do not lock repo-owned APIs. Promote future-looking items into current constraints only through a current repo decision, active plan, or explicit human instruction; use the Future Consideration Promotion Gate when classification affects current work.
- Vendored/upstream/submodule code, external package APIs, protocols, documented public behavior, and externally consumed contracts not owned solely by this repo are public/external contract decision points. Start from the simple current-scope fix and inspect available current authority to determine whether the reached contract is verified and locked. Preserve verified current contracts. Treat unresolved possible contracts and hypothetical consumers as non-blocking unless a required path depends on them; then block only that affected path, record the evidence gap and required human decision, and continue independent safe work. Do not add compatibility machinery or interrupt unrelated work for speculative consumers. If explicit current authority says compatibility is not required, proceed with the current-scope fix and document the behavior/API change clearly.
- Preserve real constraints: current tests, current audited callers, active repo policy, explicit user instructions, and locked decisions. Keep current blockers separate from future caveats. Do not add compatibility matrices, broad design docs, or extra review gates for routine internal refactors or repo-owned preview API adjustments unless another repo policy already requires them.

## Planning, Evidence, And Completion Integrity

- Authorized implementation defaults to end-to-end `build` with a lightweight scope/acceptance checklist. Task size, cross-layer or multi-step work, risk labels, upstream/runtime/sidecar/artifact or release work, parallel writers, branch integration, and manual/resource blockers do not by themselves require a dated plan or a switch to `design`.
- Formal planning is required only when the user explicitly requests it (including max-confidence), or a named current task-specific contract requires pre-implementation design approval. Identify that contract when it blocks a path. Historical plans and superseded category lists do not create such a requirement. Preserve genuine unresolved current decisions without turning routine implementation choices into design gates.
- Read designated plans and respect the active role's plan-writing limits. Do not require `build` to create or maintain a formal plan, shadow its configured prompt, or disguise a plan under another filename. Existing plans can remain design evidence while implementation records actual outcomes in owning docs and the handoff; no role switch is needed merely to update a ledger.
- Docs must stay current on every substantive response. If scope, boundaries, architecture, contracts, workflow, or validation expectations change, update repo docs in the same turn.
- Formal plans include a flat done ledger and `Manual Blocker And Bypass Ledger` when authored or maintained by a role allowed to do so. Otherwise use the task checklist and relevant owning repository documentation for actual evidence; a missing plan is not a reason to manufacture another planning artifact.
- Missing credentials, tools, custom sidecar artifacts, provider accounts, manual validation, external mutations, product decisions, and fallback/bypass behavior must be recorded durably when they affect completion, with a concise handoff summary. Use owning docs, or an existing plan when the active role may maintain it. Keep explicit scoped manual-QA confirmation and block only the claim/path missing required evidence.
- Source-only proof, fake-server proof, local fixtures, dev-only paths, capability gates, skipped tests, fallback behavior, or bypasses do not satisfy runtime/artifact/provider/manual-proof requirements unless the narrower scope is explicitly accepted and durably recorded. Document form does not relax proof or approval requirements.
- Direct build and final QA own end-to-end completion. In an explicitly coordinated source/QA route, implementation supplies all substantial capabilities and central connections, may preserve provisional candidate commits, and hands ordinary finishing defects and unrun QA forward as required `QA Starting Issues`. `READY_FOR_QA` is not product acceptance. QA finishes and proves the candidate; a genuinely missing substantial system or necessary material architectural departure requires a human decision, not compensating machinery.
- For upstream source tasks, a complete validated local parent handoff may intentionally contain a local-only gitlink in the retained assigned worktree. That publication state does not make the requested implementation incomplete or blocked; only authorized remote closeout remains unperformed. Do not conflate deferred push state with unfinished code, docs, tests, sidecar proof, validation, or local commits.
- Clean completion wording is allowed only when every requested item is implemented and validated, explicitly out of scope, or blocked with the blocker named; docs are current; validation is honestly reported; and required local handoff is complete.
- Every final response that reports branch, worktree, commit, push, merge, cleanup, blocked, incomplete, or handoff state must end with one single-sentence state line stating the current quality/state and where the work lives now.

## Risk-Triggered Workflow Policy Review

Independent read-only review is required when workflow-policy work materially affects a named hard-risk boundary: security/secrets, destructive cleanup or data loss, publication/outgoing history, filesystem/protected-root/worktree/branch authority, parallel-writer integration, broad cross-cutting policy, locked external contracts, or an equivalent current risk required by the user or repo authority. Ordinary bounded policy edits do not require independent review solely because they are semantic.

Use one review lane per materially distinct risk/evidence seam rather than a fixed count; honor explicit user-requested counts. Complete one initial wave, consolidate by mechanism, repair through the informed write owner, and use targeted re-review unless a named material invalidation requires a new cumulative pass. Record scopes, privacy-safe task/session aliases when available, and synthesis in owning repository documentation, or an existing plan when the active role may maintain it. Required review is not an automatic formal-plan/design prerequisite and never bypasses validation, docs, or handoff requirements.

## Subagent Defaults

- When the user explicitly asks for subagents in this repo, default to `gpt-5.5`.
- Choose role by purpose and reach: the write owner implements/validates/commits, `scout` answers one bounded evidence gap or light review, and `investigate` handles deep/comprehensive/root-cause/max-confidence or hard-risk read-only work.
- Choose model/reasoning depth separately from role. Use `xhigh` reasoning for high-uncertainty planning, architecture, contracts, workflow authority, completion integrity, filesystem boundaries, merge/cleanup, and similarly difficult work when available; `xhigh` wording alone does not select an agent role.
- Read-only subagents may share current repo state for audits. Write-capable parallel implementation requires separate agent threads with separate task worktrees and task branches.
- A fresh sequential writer may inherit the assigned task workspace only after the previous writer is terminal/quiescent and ownership is explicitly transferred and reverified. Extra worker worktrees are temporary: the coordinator owns their integration and same-prompt cleanup, not the user or a later push.
- The coordinator remains responsible for synthesis, durable docs, validation, commits, blocker/ledger reconciliation, and final completion integrity.

## Future Consideration Promotion Gate

Future-looking, deferred, maybe-someday, research-only, historical, external/upstream-owned, and transient conversational items are not current obligations by default. Keep them out of active implementation scope, current gaps, roadmap obligations, public API or compatibility promises, validation requirements, current-plan routing, and completion criteria unless explicit current authority promotes them. When classification affects current work, inspect the current user request, authority docs, and active plan; use non-promotion as the safe default, continue unaffected work, and block only a path that depends on an unresolved current contract or scope decision. Record any genuine unresolved choice in the final `Human Decisions`; do not interrupt an active run with a speculative promotion question.

Use `docs/playbooks/future-consideration-promotion-gate.md` when classification affects current work. Historical plans are execution records, not workflow authority.

## Avalonia And Sample Rules

- Avalonia Developer Tools are prohibited in this repository. Do not add or install `AvaloniaUI.DiagnosticsSupport`, `AvaloniaUI.DeveloperTools`, `Avalonia.Diagnostics`, `.WithDeveloperTools()`, `AttachDeveloperTools()`, or `AttachDevTools()`, even when generic Avalonia documentation or MCP guidance recommends diagnostics migration. Headless tests, Skia snapshots, Live Smoke rendering, and normal application behavior do not depend on Developer Tools.
- The main UI artifact should start as one embeddable `UserControl`; move to a custom control only if templating/styling needs justify it.
- Keep Avalonia-specific code at the control layer. If upstream OpenCode code needs seams, keep them generic enough for future non-Avalonia consumers.
- Keep the control independent of top-level `Window`, navigation shell, DI container, or global app service assumptions.
- Prefer styled properties, resource keys, and template hooks over host-side template forks for routine theming.
- Include obvious accessibility affordances when touching UI; formal accessibility validation is a later post-RC pass unless a current plan explicitly opts in.
- Do not create `samples/OpenCodeAvalonia.SampleOrchestration`, a matching test project, or an equivalent sample orchestration layer.
- If DebugHost and SampleHost repeat runtime/session/control integration code, improve `src/OpenCodeAvalonia.Runtime`, `src/OpenCodeAvalonia.Core`, or `src/OpenCodeAvalonia.Controls`; do not add a shared sample orchestration engine.
- The sample host should open URLs, files, and editor targets through the operating system or host callbacks rather than embedding those surfaces.
- Parallel Zellij visual/layout agents should stay in separate task worktrees/branches, keep changes sample-local unless a real reusable gap is found, and name any intentional overlap before touching the same XAML/code/test files.

## Update Guidance

- Update `docs/architecture/current-state.md` when live repo truth changes.
- Update `docs/architecture/product-boundary.md` when product-vs-sample boundaries change.
- Update `docs/reference/control-contract.md` when public control inputs, outputs, or lifecycle rules change.
- Update `docs/architecture/repo-map.md` when paths or project layout change.
- Add or update a decision note under `docs/decisions/` when a change should become durable repo policy.
