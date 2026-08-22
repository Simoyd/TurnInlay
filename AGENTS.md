# AGENTS.md

## Mission

This repository builds OpenCodeAvalonia: a control-first Avalonia/.NET framework foundation for embedding OpenCode-backed AI sessions in host-owned ADEs and internal developer tools.

The supported product boundary is the reusable control/runtime/contracts foundation under `src/`. The DebugHost and Zellij SampleHost under `samples/` are starter/proof paths, not the canonical product shell. Host apps own shell layout, workspace identity, storage policy, auth/secrets, approval policy, surrounding tools, and business-specific workflow.

## Critical Non-Negotiables

- OpenCodeAvalonia is the current authority for this repo. DayTrading, BurnWindow, and PnL-Drive are historical inspirations, not live policy authorities.
- Read this file in full before substantive work and reread it in full after every compact, compaction, resume, or context loss.
- Before substantive work, load `worktree-flow` for generic protected-root and task-worktree principles. This repository's stricter local-only rules override every fetch/push/remote closeout step in that generic skill.
- Normal write work is WSL-first: use an exclusive task worktree under `/home/operator/source/repos/worktrees`, branched from the current local `dev_local`, and never edit the protected root for feature/fix work.
- The protected WSL root is `/home/operator/source/repos/OpenCodeAvalonia` and stays on local `dev_local`.
- **Absolute agent remote prohibition:** agents must never contact or mutate a Git remote or repository API. Do not fetch, pull, push, clone, run `ls-remote`, update/prune remotes, initialize a submodule from a URL, dispatch remote CI, publish refs/tags/releases, or invoke an indirect package/build route that acquires repository content. No user phrase, including `push it`, creates an exception.
- Project OpenCode policy is deny-first: shell, LSP, and web retrieval are denied by `opencode.json` and an explicit deny-only guard under `tools/OpenCodeAvalonia.OpenCodePolicy` prevents per-agent permission overrides from reopening them. The narrowed implementation exposes no custom execution tool, so a restarted OpenCode session cannot run repository commands; `scripts/agent-local-exec.sh` remains a deterministic no-egress wrapper for separately authorized native/operator proof, not an OpenCode permission exception. Never modify global OpenCode configuration or install/configure host facilities.
- The old Windows checkout path and its `/mnt/c/...` view are not a supported active dev workspace for this environment. Do not touch them for normal repo work.
- The task branch commit is the durable handoff. Do not leave completed write work only in a worktree directory.
- **Upstream local-only rule:** upstream source and parent gitlink commits remain local. Until canonical local object retention is implemented and proven, a task that changes `upstream/opencode` may be committed and validated from its retained worktree but must not close into `dev_local` or be cleaned up.
- Do not mutate files outside this repo's authorized checkout, the assigned task worktree, or submodule checkouts under that assigned worktree when the upstream policy applies.
- Read-only investigation means no mutation: do not fetch, build, test, restore packages, initialize submodules, create worktrees, write plans, edit docs, stage, commit, push, merge, or clean up.
- Clean completion wording is allowed only after requested scope, docs, validation, ledger state, and local handoff are honestly satisfied.

## WSL Is A Known Execution Boundary

- The agent runtime metadata already identifies the platform and working directory. When it reports Linux and this repo is under the declared `/home/operator/source/repos/...` WSL paths, treat the session as WSL immediately. Do not run platform-detection probes to rediscover that fact.
- A WSL agent executes WSL-native Linux processes only. Never invoke Windows interoperability executables from WSL, including `powershell.exe`, `pwsh.exe`, `cmd.exe`, Windows `git.exe`/`dotnet.exe`, or any other `.exe` route.
- Do not map the WSL checkout to a UNC path or Windows drive, inspect Windows PATH/registry/install locations, create Windows command wrappers, alter environment variables to make Windows tools start, or dispatch Windows-hosted CI. Windows CI checkpoints are operator-owned in a separate context.
- A native Linux tool already installed inside WSL, including native `pwsh` if it exists, is distinct from Windows interop and may be used only when the task and repo route require it. Do not install missing tooling from the WSL agent context; a separately requested machine-level installation is an operator handoff outside the repo task. If a required WSL-native tool is absent, report validation as `blocked` or `not run`; do not fall back to Windows.
- Windows launch, lifecycle, packaging, or UI routes are operator-owned and must run from a separate Windows-native human context. A request made in the current WSL agent context does not authorize WSL-to-Windows interop; hand the route back to the operator instead.
- Do not experiment with a prohibited Windows route. Failed interop attempts can create garbage files or caches in the checkout and are themselves a workflow failure, not useful validation evidence.

## Repo-Specific Workflow Facts

| Item | Value |
| --- | --- |
| Reusable workflow procedure | `worktree-flow` skill |
| Worktree allocation model | `worktreeAllocationModel: dynamic-task-worktrees` |
| Protected root | `/home/operator/source/repos/OpenCodeAvalonia` |
| Protected root branch | local `dev_local` |
| Protected-root integration | `scripts/agent-closeout-dev-local.sh` fast-forwards the clean protected root on `dev_local` to a validated task tip; this is the integration operation, not a post-push mirror sync |
| Task worktree parent | `/home/operator/source/repos/worktrees` |
| Integration authority | local `dev_local` with no upstream |
| Task branch naming | short `ai/<slug>` |
| Normal handoff | local task-branch commit after validation |
| Upstream local implementation | finish and locally commit the complete upstream-plus-parent unit from the retained assigned worktree; local-only gitlink state is valid and required for exact-gitlink build/test, and publication authorization/reachability is not a local-phase prerequisite or blocker |
| Bare `push it` after this agent created a task commit | validate, then perform local closeout into `dev_local`; never execute `git push` |
| Successful-closeout cleanup | after local `dev_local` contains the exact task tip, use the guarded local cleanup route; unknown artifacts and initialized submodules block cleanup |
| Initialized-submodule cleanup | blocked until canonical local object/ref retention is implemented and proven; retain the task worktree |
| Windows app smoke from WSL checkout | Operator-owned Windows-native route only; a WSL agent never invokes it through Windows interop, even when Windows validation is requested in the WSL thread |

When generic workflow procedure is needed, use the `worktree-flow` skill instead of copying rules into this file. Keep repo docs focused on OpenCodeAvalonia-specific facts, validation commands, product boundaries, helper-script caveats, and current implementation truth.

## First 60 Seconds

1. Read this full file, then load `worktree-flow` before substantive repo work.
2. Accept the platform from the supplied agent runtime metadata. In this repo's Linux `/home/operator/source/repos/...` context, apply the WSL-native-only boundary above without running detection or Windows-tool probes.
3. Decide the mode before acting:
   - **Read-only review/investigation:** inspect files and read-only Git state only; do not mutate anything.
   - **Write or durable handoff work:** use this thread's exclusive WSL task worktree under `/home/operator/source/repos/worktrees`, created from local `dev_local` when the thread has none. After the project configuration is restarted, command execution is blocked unless a separately authorized structured execution tool is added.
   - **Local closeout:** after validation, a bare `push it` means guarded fast-forward of the protected root's local `dev_local`; no remote operation is permitted.
4. Verify location before edits and after any context loss:
   ```bash
   git rev-parse --show-toplevel
   git branch --show-current
   git status --short
   ```
5. If currently in the protected root and normal write work is requested, stop and move to the assigned task worktree or create one through the `worktree-flow` procedure.
6. Create or update a dated plan under `plans/` with a flat done ledger and `Manual Blocker And Bypass Ledger` for broad/cross-cutting/multi-phase work, hard-risk security/filesystem/destructive/publication work, multiple writers or branch integration, upstream/runtime sidecar or artifact work, release work, explicit durable-plan requests, or any task with real manual blockers/bypasses. Ordinary bounded work may use a lightweight todo/acceptance check.
7. For upstream source work, record the local upstream commit in a local parent candidate, finish the parent unit and offline validation, and retain the worktree. Changed-gitlink closeout is blocked; publication is prohibited, not deferred.
8. If the user says `push it`, finish validation and run the local `dev_local` closeout. Never contact a remote, even if the user explicitly names one.

## Common Agent Routes

| Situation | Route | Notes |
| --- | --- | --- |
| Read-only investigation | Read files and read-only Git state from an authorized checkout | No fetch/build/test/restore/submodule/worktree/plan/docs mutation. |
| Start WSL write work | From the protected root on `dev_local`, a separately authorized native/operator context may use `scripts/agent-start-task-worktree.sh <slug> <worktree-parent>` | OpenCode shell execution is denied; no fetch or remote freshness step exists. |
| Verify task worktree | `git rev-parse --show-toplevel`; `git branch --show-current`; `git status --short` | Run inside the assigned task worktree. |
| Commit task work | Native `git add`/`git commit` after status/diff/secret/conflict/validation review, or a validated repo helper when available for the current environment | Do not commit unrelated changes, secrets, generated noise, unresolved conflicts, or out-of-scope files. |
| Upstream submodule work | Use only an already-initialized checkout in the assigned task worktree | Never fetch/initialize from a URL; retain any changed-gitlink task worktree because closeout/cleanup is currently blocked. |
| C# task-worktree LSP broker | Not available to agents under the current project configuration | Project LSP is disabled; the existing broker remains a separately authorized native/operator route. |
| Windows app smoke | Operator-owned Windows-native context only. A WSL agent must not run `run-windows.cmd`, `debug-windows.cmd`, Windows `dotnet`, or any equivalent route through interop. | If requested from WSL, report the operator handoff as `not run` or `blocked`; do not probe or attempt the Windows route. |
| Fast test suite | `bash scripts/run-fast-tests.sh` | Write-mode validation only; runs the canonical `Speed!=Slow` solution selection with a whole-route watchdog, renewed per-xUnit-test deadline, and hang dumps disabled. |
| Sidecar-aware slow suite | `bash scripts/run-slow-tests-with-sidecar.sh` | Write-mode validation only; builds DebugHost without launching it, provisions/verifies the current portable artifact-RID app-local sidecar, and then runs `Speed=Slow`. |
| Risk-targeted slow tests | `bash scripts/run-slow-tests-with-sidecar.sh --filter "Risk=<area>"` | Run the matching slow risk group or exact slow test when touched code can affect it; see the Windows lifecycle exception in `docs/playbooks/test-selection.md`. |
| Docs-only validation | `git diff --check`, conflict-marker scan, targeted stale-wording scans | Use `docs/playbooks/docs-maintenance.md`; product tests are not required when product/build/runtime/contracts are untouched. |

Detailed script side effects live in `docs/playbooks/agent-workflow-scripts.md`; test selection lives in `docs/playbooks/test-selection.md`; docs validation lives in `docs/playbooks/docs-maintenance.md`.

## Validation Quick Reference

- Read-only investigations do not run build, test, restore, sidecar setup, submodule init, fetch, or worktree-creation commands.
- Docs-only writes use `docs/playbooks/docs-maintenance.md`. Semantic workflow-policy docs also need the foundational review gate and agreement checks. Product tests are `not applicable` only when product code/contracts/build/test/runtime behavior are untouched.
- The current project configuration denies agent shell and LSP execution. Required executable validation is therefore `blocked` after restart unless a separately authorized structured execution route is introduced; native/operator validation may use `scripts/agent-local-exec.sh`. Missing local packages, submodule objects, Bun dependencies, or sidecar assets never authorize remote acquisition.
- Normal code writes build when appropriate, run `bash scripts/run-fast-tests.sh`, rerun failed tests by exact name after fixing, and run every matching `Risk=<area>` slow group or exact slow test.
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
- Do not expose managed built-in sidecar endpoint/auth/process internals, add dynamic arbitrary sidecar negotiation, accept official/ambient sidecars for the built-in path, or create fake capability/product behavior.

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
- Zellij SampleHost status: the early host-owned shell proof is landed, but it is not final Zellij parity. Sample-local default shell-state persistence/recovery is implemented for no-argument/manual-smoke runs with exact persisted pane/session bindings only; archive/reopen, route-backed orphan recovery beyond exact bindings, destructive delete/kill/retention, provider/account UI, host tool mediation, final fork/select-turn parity, WU11 validation, and other non-default/later-RC recovery work remain with their owning later RC work units. Current parallel-friendly work may polish visuals and fix minor sample-local layout behavior under `samples/OpenCodeAvalonia.ZellijSampleHost` and matching tests. If a polish task exposes a reusable runtime/control gap, fix it under `src/` or fail closed; do not hide it with sample-only runtime workarounds.
- Agent-only docs keep `AGENTS.md` as the compact operating contract, `worktree-flow` as reusable Git workflow procedure, `docs/playbooks/` as detailed repo-specific procedure, `docs/architecture/current-state.md` as current truth, and `plans/README.md` as historical routing.
- Agent Git workflow policy is local-only. `dev_local` is the sole integration authority and has no upstream; task worktrees start from its current local tip, `push it` means local fast-forward closeout, and all remote reads/writes are prohibited. The current project configuration intentionally blocks executable agent workflow until a structured route is explicitly authorized; separately authorized native/operator use of the repository scripts enforces the local topology. Upstream-changing work remains committed in a retained task worktree and cannot close into `dev_local` until canonical local object retention is implemented.

## Repo-Owned API Compatibility Posture

Apply the shared primary-agent current-scope/public-contract guidance with these OpenCodeAvalonia-specific interpretations; this section narrows repo-owned preview posture without overriding higher-priority instructions.

- OpenCodeAvalonia is pre-first-RC/preview-stage. Public control/runtime/contracts APIs owned solely by this repo are not compatibility-locked unless a current repo decision, active plan, or explicit human instruction says otherwise.
- Do not preserve repo-owned API shape merely because it exists today. Design and implement the smallest correct current-scope change from current requirements, current tests, audited callers, active repo policy, and explicit user instructions. If repo-owned API shape or behavior changes, update relevant callers/docs/tests and mention it in the summary; do not stop and ask solely because a repo-owned preview API changed.
- Historical plans, future RC ideas, maybe-someday compatibility, speculative host consumers, and unknown future adopters do not lock repo-owned APIs. Promote future-looking items into current constraints only through a current repo decision, active plan, or explicit human instruction; use the Future Consideration Promotion Gate when classification affects current work.
- Vendored/upstream/submodule code, external package APIs, protocols, documented public behavior, and externally consumed contracts not owned solely by this repo are public/external contract decision points. Start from the simple current-scope fix and inspect available current authority to determine whether the reached contract is verified and locked. Preserve verified current contracts. Treat unresolved possible contracts and hypothetical consumers as non-blocking unless a required path depends on them; then block only that affected path, record the evidence gap and required human decision, and continue independent safe work. Do not add compatibility machinery or interrupt unrelated work for speculative consumers. If explicit current authority says compatibility is not required, proceed with the current-scope fix and document the behavior/API change clearly.
- Preserve real constraints: current tests, current audited callers, active repo policy, explicit user instructions, and locked decisions. Keep current blockers separate from future caveats. Do not add compatibility matrices, broad design docs, or extra review gates for routine internal refactors or repo-owned preview API adjustments unless another repo policy already requires them.

## Planning, Ledgers, And Completion Integrity

- Docs must stay current on every substantive response. If scope, boundaries, architecture, contracts, workflow, or validation expectations change, update repo docs in the same turn.
- Every active plan required by the proportional planning triggers must include a flat done ledger and `Manual Blocker And Bypass Ledger`, even when clear. Ordinary bounded work still needs a lightweight acceptance/done check.
- Missing credentials, tools, custom sidecar artifacts, provider accounts, manual validation, external mutations, product decisions, and fallback/bypass behavior must be recorded durably when they affect completion.
- Source-only proof, fake-server proof, local fixtures, dev-only paths, capability gates, skipped tests, fallback behavior, or bypasses do not satisfy runtime/artifact/provider/manual-proof requirements unless the active plan records the narrowed proof as explicitly accepted scope.
- For upstream source tasks, a complete validated local parent handoff may intentionally contain a local-only gitlink in the retained assigned worktree. Local implementation may be complete, but changed-gitlink integration and cleanup remain explicitly blocked until local object retention is proven; remote publication is never an agent route.
- Clean completion wording is allowed only when every requested item is implemented and validated, explicitly out of scope, or blocked with the blocker named; docs are current; validation is honestly reported; and required local handoff is complete.
- Every final response that reports branch, worktree, commit, push, merge, cleanup, blocked, incomplete, or handoff state must end with one single-sentence state line stating the current quality/state and where the work lives now.

## Risk-Triggered Workflow Policy Review

Independent read-only review is required when workflow-policy work materially affects a named hard-risk boundary: security/secrets, destructive cleanup or data loss, publication/outgoing history, filesystem/protected-root/worktree/branch authority, parallel-writer integration, broad cross-cutting policy, locked external contracts, or an equivalent current risk required by the user or repo authority. Ordinary bounded policy edits do not require independent review solely because they are semantic.

Use one review lane per materially distinct risk/evidence seam rather than a fixed count; honor explicit user-requested counts. Complete one initial wave, consolidate by mechanism, repair through the informed write owner, and use targeted re-review unless a named material invalidation requires a new cumulative pass. When review is triggered, record scopes, task/session identifiers when available, and synthesis in the required active plan. Review evidence never bypasses validation, docs, or handoff requirements.

## Subagent Defaults

- When the user explicitly asks for subagents in this repo, default to `gpt-5.5`.
- Choose role by purpose and reach: the write owner implements/validates/commits, `scout` answers one bounded evidence gap or light review, and `investigate` handles deep/comprehensive/root-cause/max-confidence or hard-risk read-only work.
- Choose model/reasoning depth separately from role. Use `xhigh` reasoning for high-uncertainty planning, architecture, contracts, workflow authority, completion integrity, filesystem boundaries, merge/cleanup, and similarly difficult work when available; `xhigh` wording alone does not select an agent role.
- Read-only subagents may share current repo state for audits. Write-capable parallel implementation requires separate agent threads with separate task worktrees and task branches.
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
