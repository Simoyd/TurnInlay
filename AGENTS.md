# AGENTS.md

## Mission
This repository exists to build a custom fork of OpenCode whose supported product boundary is an embeddable AI session framework for Avalonia/.NET hosts, internally framed as a control-first ADE framework foundation anchored by an embeddable Avalonia control that exposes the core OpenCode experience as a reusable black-box operator surface.

The intended downstream use case is other developers building their own ADEs around that control-first foundation.

This repo is not trying to ship one final canonical ADE product or another opinionated supported ADE shell. OpenCode upstream is already building its own ADE, and ADE workflow shape is intentionally left to downstream hosts.

The secondary artifacts are sample/debug starter paths that demonstrate integration patterns without becoming architecture authority. The accepted direction is to keep a separate one-control debug host and make the richer sample host the Zellij-parity shell; sample orchestration is rejected and must not be created.

## Critical Non-Negotiables
- OpenCodeAvalonia is the current authority for this repo. DayTrading, BurnWindow, and PnL-Drive are historical source inspirations, not live external policy authorities.
- Read `AGENTS.md` in full before substantive work and reread it in full after every compact, compaction, resume, or context loss.
- Normal write work uses this thread's exclusive task worktree under `C:\Users\operator\source\repos\worktrees`, branched from fetched `origin/dev`; never edit the protected root checkout for normal feature/fix work.
- The task branch commit is the durable handoff. Do not leave completed write work only in a worktree directory.
- Do not mutate files outside this repo's authorized checkout or the assigned task worktree, even if the user asks or says they authorize it.
- Read-only investigation means no mutation: do not fetch, build, test, restore packages, initialize submodules, create worktrees, write plans, or update docs unless the user asks for implementation.
- Preserve the product boundary: reusable control/runtime/contracts under `src/`; sample/debug starter paths under `samples/`; host apps own shell, workflow, storage, policy, auth, and surrounding tools.
- Clean completion wording is allowed only after requested scope, docs, validation, ledger state, and local task-branch handoff are honestly satisfied.

## First 60 Seconds
1. Read this full file before substantive work; after every compact, compaction, resume, or context loss, reread it in full before continuing.
2. Decide the mode before acting:
   - **Read-only review/investigation:** inspect files only; do not fetch, build, test, restore, initialize submodules, create worktrees, write plans, edit docs, stage, commit, push, merge, or clean up.
   - **Write or durable handoff work:** use the current thread's exclusive task worktree under `C:\Users\operator\source\repos\worktrees`, created from fetched `origin/dev` if this thread does not already have one.
3. For normal write work, never edit the protected root checkout `C:\Users\operator\source\repos\OpenCodeAvalonia`; verify the assigned task worktree with `git rev-parse --show-toplevel`, `git branch --show-current`, and `git status --short` before editing.
4. Keep all writes inside this repo's authorized checkout, the assigned task worktree, or that worktree's initialized `upstream/opencode` submodule when the upstream policy applies. User permission does not override the out-of-repo write ban.
5. For nontrivial write, durable handoff, semantic workflow/product/contract/validation changes, multi-agent work, merge/recovery handoff, or any task with manual blockers/bypasses, create or update an active dated plan with a flat done ledger plus `Manual Blocker And Bypass Ledger`; small mechanical multi-file edits that do not change semantics, commands, contracts, validation obligations, build/test files, runtime behavior, or product boundaries may use a lightweight done ledger instead.
6. If the user says `push it` after a task-branch commit, run the documented merge-to-`origin/dev` closeout; do not push the task branch unless the user explicitly asks to push that specific branch.

## Common Agent Commands
Commands below are routes, not permission to bypass the mode rules. Anything that writes files, initializes dependencies, builds, tests, fetches, creates worktrees, or sets up sidecars is forbidden in read-only mode. Evaluate known preconditions before choosing a command: workflow scripts are helper/guard wrappers, not probes to run when failure is already expected.

| Situation | Preferred command or route | Mode and notes |
| --- | --- | --- |
| Start write work when this thread has no task worktree | `scripts/agent-start-task-worktree.ps1 -TaskSlug <slug>` from the protected root | Write-mode only; first verify only `C:\Users\operator\source\repos\worktrees` as the parent. This narrow helper remains preferred for task-worktree creation. |
| Verify task worktree before edits or after context loss | `git rev-parse --show-toplevel`; `git branch --show-current`; `git status --short` | Run inside the assigned task worktree. |
| Commit completed task work | `scripts/agent-commit-task.ps1 -Message "<message>" -All` or explicit `-Paths @(...)`, or equivalent native `git add`/`git commit` after the same guards | Write-mode only; review status/diff, staged scope, secret-looking files, conflicts, and validation first. |
| Upstream submodule work | `scripts/agent-opencode-submodule.ps1 -Action Init`, `PrepareBranch`, `PublishCurrent`, `VerifyGitlink` | Write-mode only inside the assigned parent task worktree; source proof is not sidecar artifact proof. |
| Authorized merge to `origin/dev` | Preflight-driven native Git sequence in the task worktree; optional protected-root helper scripts only when their preconditions are true | Only after explicit merge/push closeout authorization; do not push the task branch itself. |
| Prepared fast-path closeout | `scripts/agent-merge-to-dev-fastpath.ps1 -TaskWorktree <path> -PriorValidationEvidence <evidence>` | Optional helper only for clean, already-integrated, already-validated task branches; do not run it to discover known-missing preconditions. |
| Merge recovery after interrupted closeout | `scripts/agent-recover-merge-closeout.ps1 -TaskWorktree <path> -TaskBranch <branch> -ExpectedOriginDevCommit <hash>` | Only when push succeeded but root-sync/cleanup was interrupted. |
| Fast test suite | `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` | Write-mode validation only; use wide timeouts from `docs/playbooks/test-selection.md`. |
| Risk-targeted tests | `dotnet test OpenCodeAvalonia.sln --filter "Risk=<area>"` | Run matching slow/risk group when touched code can affect it. |
| Docs-only validation | `git diff --check`, conflict-marker scan, targeted stale-wording scans | Use `docs/playbooks/docs-maintenance.md`; product tests are not required when product code/contracts/build/test/runtime behavior are untouched. |

Detailed preflight steps, script behavior, and side effects live in `docs/playbooks/agent-workflow-scripts.md`; test selection lives in `docs/playbooks/test-selection.md`.

## Testing Quick Reference
- Read-only investigations do not run build, test, restore, sidecar setup, submodule init, fetch, or worktree-creation commands.
- Docs-only writes run docs validation from `docs/playbooks/docs-maintenance.md`; when the edit changes commands, workflow semantics, contracts, build/test files, runtime behavior, sidecar expectations, or validation requirements, also satisfy the matching gate/review/parser/agreement checks and report product tests as `not applicable` only when product behavior is untouched.
- Normal code writes use the gated test-selection workflow: build when appropriate, run `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"`, rerun every failed test by exact name after fixing it, and run every matching `Risk=<area>` slow group or exact slow test.
- Runtime route/event/sidecar claims require live proof against the repo-selected current-RID custom sidecar path, or explicit capability-gated/fail-closed behavior; fake servers and source tests are supplemental only.
- Report validation exactly as passed, failed, timed out, not run, blocked, or not applicable. Do not imply skipped validation passed.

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
| `plans/` | Dated execution records, active work ledgers, gap ledgers, and historical evidence. |

## Where Code Goes
| If changing or adding | Put it here | Do not put it here |
| --- | --- | --- |
| Public normalized contracts and host-facing DTOs | `src/OpenCodeAvalonia.Core` | Samples or raw upstream-specific UI code |
| Reusable Avalonia control UI | `src/OpenCodeAvalonia.Controls` | Sample shell projects |
| Runtime startup, sidecar, session, HTTP/SSE, snapshots, catalog integration | `src/OpenCodeAvalonia.Runtime` | Sample orchestration or sample-only managers |
| One-control smoke/debug behavior | `samples/OpenCodeAvalonia.DebugHost` | Product assemblies unless reusable |
| Zellij-style sample shell/layout behavior | `samples/OpenCodeAvalonia.ZellijSampleHost` | `OpenCodeControl` or product contracts |
| Product tests | `tests/OpenCodeAvalonia.*.Tests` | Sample projects except sample-local helpers |
| Shared reusable DebugHost/SampleHost integration | `src/` | `samples/OpenCodeAvalonia.SampleOrchestration` |
| Durable policy | `docs/decisions/` | Dated plans only |
| Repeatable procedures | `docs/playbooks/` | Long examples in `AGENTS.md` |
| Current implementation truth | `docs/architecture/current-state.md` | `AGENTS.md` chronology |
| Historical execution evidence | `plans/` | Current authority docs |

## Current Repo Truth
- Current implementation truth lives in `docs/architecture/current-state.md`; current plan routing and historical-plan hazards live in `plans/README.md`; durable decisions route through `docs/decisions/README.md`.
- The product boundary is a control-first ADE framework foundation: reusable contracts/runtime/control under `src/`, DebugHost and Zellij SampleHost under `samples/`, and no `SampleOrchestration`.
- Built-in runtime support is custom-sidecar-only, 1:1 repo-selected-version-locked, and first-RC current-RID only. Official sidecars, old caches, ambient `PATH`, arbitrary custom suffixes, dynamic sidecar negotiation, and multi-RID first-RC claims are rejected.
- Shared built-in sidecar leasing, manager-owned `/global/event`, coherent provider/agent/command bootstrap facts, route-backed session catalog/navigation facts, cross-workspace isolation hardening, sidecar startup/connection security, layout-aware transcript bottom-follow proof, and the early Zellij sample shell proof are implemented. Broader WU7/WU10 operator parity, WU9 provider/account boundary audit, WU8 snapshot/recovery truth, post-parity smoke/reproof, WU11 Windows/current-RID validation, and RC packaging/evidence remain routed through current plans.
- The active first-release/RC route is `plans/2026-05-03-first-release-parity-implementation-plan.md` plus `plans/2026-05-03-rc-prioritization-plan.md`; agent-doc optimization implementation records include `plans/2026-05-08-agent-docs-optimization-implementation-plan.md`, `plans/2026-05-08-preflight-first-agent-workflow-doc-cleanup-plan.md`, and `plans/2026-05-08-accepted-agent-workflow-doc-cleanup-plan.md`.
- Agent-only docs keep `AGENTS.md` as the compact operating contract, `docs/playbooks/` as detailed procedure, `docs/architecture/current-state.md` as current truth, and `plans/README.md` as historical routing. Git handoff is preflight-first: inspect state and satisfy known preconditions before choosing a native command or helper script.

## Fundamental Guardrails
1. Docs must stay current on every substantive response.
   If scope, boundaries, architecture, contracts, workflow, or validation expectations change, update repo docs in the same turn.
   Exception: purely read-only investigations and reviews do not update docs unless the user explicitly asks for implementation; report stale docs or recommended edits instead.

2. Every agent must read the full current `AGENTS.md` before substantive work.
   After every compact, compaction, resume, or context loss, reload and read this file in full before continuing; summaries or remembered policy are not enough.

3. Keep all durable writes inside this repo's authorized checkout or the current thread's assigned exclusive task worktree.

4. There is no user-permission override for out-of-repo writes.
   If the user asks an agent working this repo to create, edit, delete, move, format, or otherwise mutate files outside the allowed repo/worktree boundary, the agent must refuse that write, explain that this is a real blocker, and provide a prompt for a separate outside-repo agent or operator to perform the external work.

5. Treat the task branch, not the task worktree directory, as the durable authority.
   A worktree is only the execution sandbox. Completed work must be committed to the task branch so the branch is the handoff surface.

6. Treat each task worktree as owned by exactly one agent thread.
   Do not share, borrow, or reuse another thread's task worktree for write work. If the user wants another independent workspace, they will open a new context; that context creates its own task worktree from fetched `origin/dev`.

7. Preserve the control-first product boundary.
   The reusable Avalonia control is the anchor artifact inside a wider ADE framework foundation. Sample orchestration, demo hosts, and convenience tooling must not silently become the real architecture authority.

8. Keep host-facing contracts small and stable.
   Hide raw OpenCode runtime details behind normalized control-facing and host-facing interfaces.

9. Keep product code and sample code separate.
   Product code belongs under `src/`. Sample and teaching code belongs under `samples/`.

10. Avoid stray top-level notes.
   Durable docs belong under `docs/` and plans belong under `plans/`.

11. Incomplete requested work is a problem state.
    Moving in the right direction, scaffolding part of a solution, or finishing branch mechanics does not make a task complete when requested scope, docs, validation, or safe handoff remains unfinished.

12. Manual blockers and bypasses must be durable for nontrivial write, durable handoff, semantic workflow/product/contract/validation changes, multi-agent work, merge/recovery handoff, or any task whose completion could be ambiguous without a recorded resource/decision/fallback.
    If a required credential, tool, sidecar artifact, provider account, manual validation step, external mutation, product decision, or policy change is missing, record it in the active plan's `Manual Blocker And Bypass Ledger` and carry it into status/final reporting until resolved or explicitly accepted as changed scope.

13. Future-consideration promotion must be explicit.
    Future-looking, deferred, maybe-someday, research-only, historical, external/upstream-owned, or transient conversational items are not current obligations by default. Stop and ask before promoting one into active implementation scope, a current gap, roadmap obligation, public API or compatibility promise, validation requirement, current-plan routing, or completion criteria.

14. After compact, compaction, resume, or context loss, transient future context is not scope.
    Only the explicit current user request, current authority docs, and active plan count as scope unless the user explicitly re-promotes the transient future context.

## Absolute Filesystem Write Boundary
- This repo's agents may only mutate files in this repository's authorized checkout, the current thread's assigned task worktree, and submodule checkouts under that assigned worktree when the upstream-update policy explicitly applies.
- Creating, using, and later removing the current thread's assigned Git worktree under `C:\Users\operator\source\repos\worktrees` is allowed because that path is the repo's assigned task-worktree boundary.
- The protected root checkout may only be mutated by the narrow root-sync operations explicitly listed in the merge-to-`origin/dev` workflow, and never for normal feature or fix edits.
- No agent may create, edit, delete, move, format, chmod, rename, or otherwise mutate files in user profile folders, sibling repos, arbitrary parent folders, package caches, global tool caches, global Git config, temp handoff folders, manually preserved sidecar folders, runtime sidecar caches, or another agent's worktree.
- This ban applies even when the user explicitly requests or authorizes the out-of-repo write. The old user-permission override no longer exists for this repo.
- If requested work cannot be completed without an out-of-repo mutation, report `Blocked`, name the exact external path or resource if known, explain why the repo agent cannot touch it, and provide a concise prompt that the user can give to a separate outside-repo agent or operator.
- Do not make a best-effort external cleanup, convenience copy, cache deletion, local tool configuration change, or global configuration change from this repo context. If it is outside the allowed boundary, it is a blocker or a separate handoff.
- Reading or checking an exact external path is allowed only when needed to verify a documented blocker, prove that a previously recorded external dependency is absent, or avoid a write. Do not broaden that into exploratory listing of parent directories outside the allowed boundary.

## Worktree-First Agent Workflow

### 0. Read-Only Investigation Or Review Mode
- Read-only investigations, audits, reviews, and diagnosis-only tasks do not require creating or entering a task worktree, creating a plan file, updating durable docs, committing, or otherwise mutating files.
- This exception applies only while the agent performs no writes. Do not create, edit, delete, format, stage, commit, push, merge, clean up worktrees, initialize submodules, install dependencies, restore packages, run builds/tests that write outputs, or run commands whose purpose is to mutate files.
- Treat `git fetch`, `git submodule update --init`, package restore, sidecar setup, build, and test commands as mutations for read-only mode unless the user explicitly authorizes implementation/write work.
- Read-only commands and file inspections may run from the protected root checkout when no write task is active, while still respecting the absolute filesystem write boundary and the rule to read `AGENTS.md` in full before substantive work.
- If a read-only investigation finds stale docs, missing validation, unsafe workflow wording, or recommended edits, report those findings and proposed changes rather than applying them unless the user explicitly asks for implementation.
- If the user asks to implement findings or if the task becomes write work, switch to the normal worktree-first workflow before any mutation.
- For read-only investigations, do not create/update plans or ledgers; report any recommended ledger rows in the response for a future write task.

### 1. Normal Write Task
- Use remote `dev` (`origin/dev`) as the integration authority.
- Treat the root checkout as protected and keep it on local `dev`.
- Never edit, patch, format, merge, resolve conflicts, or commit from the root checkout during normal task work.
- Never go to another workspace, including the root checkout or another agent's worktree, to check out branches, switch branches, edit files, resolve conflicts, format, merge, commit, or otherwise advance your task.
- The only routine cross-workspace exceptions are the post-merge root synchronization check and completed task-worktree removal described below. Root synchronization is limited to status, branch, fetch, ancestry, fast-forward, and recorded-gitlink submodule update operations and must not include checkout, edits, conflict resolution, or normal commits.
- Never make feature or fix edits directly on `main` or `dev`.
- For every write task, fetch remote refs and create a dedicated Git worktree under `C:\Users\operator\source\repos\worktrees` from the latest `origin/dev` only when the current thread does not already have an assigned task worktree.
- Prefer `scripts/agent-start-task-worktree.ps1 -TaskSlug <slug>` from the protected root checkout for task-worktree creation so the exact parent, branch name, fetch, base ref, and clean-state checks run consistently. This start helper is intentionally narrow. The script must not be used from an existing task worktree to create a second sibling task worktree.
- When verifying the parent directory for task-worktree creation, verify only `C:\Users\operator\source\repos\worktrees`. Do not request, read, list, or use `C:\Users\operator\source\repos` for this purpose.
- A task worktree is exclusive to the agent thread that created or was assigned it. No other thread should enter it for write work or use it as a scratch workspace.
- Once a thread has an assigned task worktree, continue all follow-up reads, edits, patches, shell commands, tests, docs updates, and commits for that thread inside that same worktree until the user asks to merge, end, or explicitly switch.
- Do not mutate files outside the assigned repo/worktree boundary for convenience, cache management, artifact preservation, user-profile setup, sibling-repo changes, or tool configuration. User permission does not override this ban.
- If a repo task requires an out-of-repo file mutation, stop and provide a handoff prompt for a separate outside-repo agent or operator; do not perform the write from this repo context.
- Do not create a second task worktree in the same thread just because the scope changes, a follow-up request arrives, or documentation needs updating.
- If the user wants another workspace for separate work, they will create a new context; the new context must create its own task worktree from fetched `origin/dev` instead of using this thread's worktree.
- Use a short task branch name such as `ai/<task-name>`.
- The worktree directory is an execution sandbox, not the authority. The task branch commit is the authority and handoff surface.
- Normal write tasks end with a local commit on the task branch after validation. Do not leave completed write work only in the task worktree.
- `scripts/agent-commit-task.ps1` is an optional guard helper for local task-branch commits after reviewing status/diff; native `git add`/`git commit` is acceptable only when the same root, branch, conflict, staged-scope, secret-name, validation, and reporting checks are explicitly satisfied.
- Do not ask whether routine completed write work should be committed. Commit it locally to the task branch as part of completion.
- Do not push task branches to the server. Keep task-branch commits local unless the user explicitly asks to push that specific task branch. A bare `push it` is not explicit branch-push permission; it means merge the committed task branch to `origin/dev` through the normal documented merge-to-dev procedure.
- If a safe task-branch commit cannot be made because the worktree contains secrets, unrelated user changes, unresolved conflicts, or out-of-scope files, stop and report the blocker instead of committing those changes.
- If validation fails after an otherwise complete change, document the failure in the plan/final response and commit the best complete task state unless one of the blockers above prevents a safe commit.
- If a tool cannot set its working directory to the task worktree, every file path passed to that tool must be prefixed with the task worktree path.
- Before editing, and after any compaction, resume, or context reset, verify location with `git rev-parse --show-toplevel`, `git branch --show-current`, and `git status --short`.
- If currently in the root checkout, stop and move to the assigned task worktree, or create one only if this thread has no assigned task worktree yet.
- After committing, report the worktree path, branch name, commit hash, verification status, and a short summary.
- Do not merge into `dev` unless explicitly asked.

### 1A. Upstream OpenCode Update Tasks
When the user asks to update upstream OpenCode, `upstream/opencode`, the OpenCode fork, or equivalent, treat that request as a normal OpenCodeAvalonia write task plus a coordinated upstream workspace when needed:

- Start from the current thread's assigned OpenCodeAvalonia task worktree, or create one under `C:\Users\operator\source\repos\worktrees` from fetched `origin/dev` if the thread has none.
- If upstream inspection or source edits are needed, initialize or update `upstream/opencode` inside that same task worktree. Do not use the protected root checkout's submodule directory or another agent's initialized upstream checkout.
- Prefer `scripts/agent-opencode-submodule.ps1 -Action Init`, `PrepareBranch`, `PublishCurrent`, and `VerifyGitlink` for upstream submodule workflow checks and publication. The script proves source commit fetchability only; runtime-consuming seams still need sidecar proof or fail-closed capability gating.
- If the update only advances `upstream/opencode` to an existing upstream commit or release, commit the changed submodule gitlink plus the rationale and validation notes on this repo's task branch.
- If the update edits upstream OpenCode source, commit the upstream source change first inside the task worktree's `upstream/opencode` checkout, then commit the parent repo gitlink plus docs/plan updates on this repo's task branch.
- If the update edits upstream OpenCode source, publish the submodule commit through a task-scoped `avalonia/...` branch on `Simoyd/opencode` according to `docs/decisions/2026-04-28-upstream-submodule-task-branch-publication.md`; this narrow upstream branch push is pre-authorized for gitlink fetchability and does not authorize pushing the parent task branch.
- Do not avoid or defer a needed upstream OpenCode source change merely because it crosses the submodule boundary. Proceed through the documented submodule workflow, and stop only for concrete failures such as unsafe content, credential failure, non-fast-forward branch collision, validation failure that cannot be fixed in scope, or missing sidecar artifact proof.
- The parent OpenCodeAvalonia task-branch commit is the required durable handoff. Do not consider the upstream update complete if only the submodule checkout or upstream submodule commit changed.
- If OpenCodeAvalonia product code calls, advertises, or depends on a route/event/behavior added by the upstream source change, the update is still incomplete until the supported runnable sidecar path is handled. Either update and document the sidecar artifact provenance/resolver path and validate the real running artifact, or make the feature capability-gated/fail-closed for artifacts that do not contain the upstream change.
- Rebase/port fork changes onto the intended upstream release before claiming an upstream version bump. Do not leave `upstream/opencode` on an older lineage while separately bumping the supported custom sidecar pin to a newer release unless the divergence is explicitly documented and no product runtime code depends on the older-lineage fork changes.
- Plans for upstream-runtime work must include a source-vs-artifact matrix: upstream commit and base/tag, parent gitlink, resolver release repository/tag or app-local/override artifact path, runtime cache key if relevant, capability gate or unsupported-artifact behavior, and the live-sidecar validation command.
- Source-level tests, Bun tests, and fake-server .NET tests validate implementation shape only. They do not prove supported runtime availability. New runtime seams require live validation against the same custom sidecar path the supported runtime launches, or an explicit documented statement that the seam is dev-source-only and unavailable through built-in sidecar startup.
- Before merging a parent task branch that references a new upstream submodule commit to `origin/dev`, verify that the upstream commit is reachable from the configured submodule remote. If it is not reachable, publish the safe task-scoped upstream submodule branch under the 2026-04-28 decision when possible; if publication fails, stop and report the exact failure stage, command, parent/submodule branch and commit state, remote URL, target branch, reachability state, sidecar proof state, and required next action.
- Do not push upstream branches, fork branches, or task branches unless this file's documented submodule-publication decision authorizes the narrow upstream `Simoyd/opencode` task-branch push, the user explicitly authorizes that specific push, or the documented merge-to-`origin/dev` procedure authorizes the parent repo update.

### 1B. Completion Integrity Gate
Before any agent reports `complete`, `done`, `No problems`, or equivalent clean handoff wording for write work, it must audit the requested scope against actual evidence.

- Derive a flat done ledger from the user's request, active plan, affected docs, validation expectations, and branch/handoff requirements. For nontrivial work, keep that ledger in the active dated plan or todo list rather than only in chat.
- Each user-requested item must end in exactly one honest state: implemented and validated, explicitly out of scope by user instruction, blocked by a named dependency, or incomplete with the remaining work named.
- Do not mark a plan checklist item complete until its implementation, durable docs, required validation, and local task-branch commit evidence are all present, unless the checklist item itself is only an earlier planning/research step.
- Partial implementation, TODO-only scaffolding, unrun required validation, stale durable docs, uncommitted completed work, unresolved acceptance criteria, unsafe commit blockers, or uncertainty about whether scope is satisfied are incomplete/problem states.
- If validation cannot be run, distinguish `not run`, `blocked`, `timed out`, `failed`, and `not applicable`; do not collapse them into success wording.
- Before status or final reporting for any nontrivial work unit, check the active plan's `Manual Blocker And Bypass Ledger`. Report `Manual blocker/bypass ledger: clear.` when it is clear, or report the exact open item count and concrete resource/decision/fallback when it is not clear.
- Clean completion wording is allowed only when the manual blocker/bypass ledger is clear or every non-clear row is explicitly out of scope or accepted by the user as changed scope.
- Source-only proof, fake-server proof, local fixtures, dev-only paths, capability gates, skipped tests, fallback behavior, or bypasses do not satisfy a requested runtime/artifact/provider/manual-proof requirement unless the plan records that narrowed proof as explicitly accepted scope.
- Conversational user QA satisfies a manual/provider/runtime proof requirement only after an explicit manual QA acceptance checkpoint is asked and directly accepted. The checkpoint must record the specific claim, covered scenarios, uncovered scenarios, and whether unaccepted cases fail closed, remain deferred, or stay blocked.
- If a task is too large to close in the current turn, keep working while feasible. If it still cannot close, report `Incomplete` or `Blocked`, name what was finished and what remains, and say where the partial state lives.
- Subagent findings are evidence, not completion proof. The coordinating agent owns the final audit against current diff, docs, validation output, and git state.
- Never use `No problems` when any requested scope remains incomplete, any required validation is missing without an explicit acceptable reason, docs are stale for a substantive change, or the work cannot be safely committed/pushed according to the active workflow.

### 1C. Manual Blocker And Bypass Ledger
Every active plan required by the Planning Default must include this table, even when clear:

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| None | None | None | None | None | Not needed | Clear | Continue |

Use this ledger for missing credentials, missing tools, provider/quota/cost needs, absent custom sidecar artifacts, manual accessibility checks, release publication/signing credentials, out-of-repo mutations, product-policy decisions, and any fallback/bypass that would otherwise make completion ambiguous. Read-only reviews should recommend ledger rows in chat only unless and until the work enters write mode.

Use an explicit manual QA acceptance checkpoint when the user offers manual/provider/runtime validation as the evidence that resolves a ledger item. Do not infer acceptance when the user misses, ignores, or ambiguously answers the checkpoint; ask again later when it is blocking or continue unrelated work.

Do not silently bypass requirements. If a fallback is used, name it, say what it proves and does not prove, and keep the work `Incomplete` or `Blocked` unless the user explicitly accepts the changed scope.

### 1D. Future Consideration Promotion Gate
Future-looking, deferred, maybe-someday, research-only, historical, external/upstream-owned, and transient conversational items are not current obligations by default.

- Stop and ask before promoting such an item into active implementation scope, a current gap, roadmap obligation, public API or compatibility promise, validation requirement, current-plan routing, or completion criteria.
- Stop and ask when a plan, API, code change, docs route, validation expectation, or completion audit would differ depending on such an item.
- Do not stop for routine current-scope work, targeted supersession notes that only prevent stale guidance, or wording that clearly labels an item as future-only, historical, superseded, rejected, external-owned, or out of scope.
- Treat chat-only future-consideration items as non-authoritative by default; during write work, record explicit user promotion answers durably in the active plan or owning authority doc.
- Use the taxonomy and ledger template in `docs/playbooks/future-consideration-promotion-gate.md` when classification affects current work.
- After compact, compaction, resume, or context loss, only the explicit current user request, current authority docs, and active plan count as scope unless the user explicitly re-promotes transient future context.

### 2. Final Response State Line
- Every final response that reports branch, worktree, commit, push, merge, cleanup, blocked, incomplete, or handoff state must make its very last line a single sentence that states the current quality/state and where the work lives now.
- The state line must be one sentence only; do not put bullets, extra notes, caveats, or another sentence after it.
- Larger status, validation details, changed files, blockers, and nuance may appear earlier in the response, but the final line must be enough for a client showing only the last few lines.
- Clean state wording such as `Complete`, `Done`, or `No problems` is allowed only after the Completion Integrity Gate passes for all requested scope.
- For completed local task-branch work, include that the work is committed, the task branch, and the worktree path or commit hash.
- For authorized merge-to-dev or bare `push it` closeout, include that the work was pushed to `origin/dev`, whether cleanup completed, and the final remote commit hash when available.
- For blocked or incomplete work, start from `Blocked` or `Incomplete`, include the blocking nuance or remaining work, and say whether the current state is committed, uncommitted in a worktree, pushed to `origin/dev`, or awaiting user input.
- Example local handoff: Complete; the work is committed on branch `ai/example` at commit `abc1234` in worktree `C:\Users\operator\source\repos\worktrees\OpenCodeAvalonia-example`.
- Example pushed handoff: Complete; the work is pushed to `origin/dev` at commit `abc1234` and the task worktree was cleaned up.
- Example nuanced handoff: There are validation nuances around the sample host smoke path, but the work is committed on branch `ai/example` at commit `abc1234` in worktree `C:\Users\operator\source\repos\worktrees\OpenCodeAvalonia-example`.
- Example blocked handoff: Blocked on the provider credential decision; the partial work is uncommitted in worktree `C:\Users\operator\source\repos\worktrees\OpenCodeAvalonia-example` on branch `ai/example`.
- Example incomplete handoff: Incomplete because sample-host proof tests are still failing; the partial work is committed on branch `ai/example` at commit `abc1234` in worktree `C:\Users\operator\source\repos\worktrees\OpenCodeAvalonia-example`.

### 3. Merge To Remote Dev And Close Worktree
When the user says “merge to dev”, says `push it` with no other context after this agent has created a task-branch commit, or otherwise clearly asks to integrate the task branch into `dev`, treat `dev` as remote `origin/dev` unless the user explicitly says otherwise:

- Detailed command sequences, helper-script arguments, recovery shapes, and final-report fields live in `docs/playbooks/agent-workflow-scripts.md`; this section keeps the non-negotiable closeout contract.
- Use a preflight-first closeout. Do not run merge/fast-path scripts as probes for expected failure. If a script reports `[agent-workflow:blocked]`, record the stage/reason/details and fix the named state inside the assigned task worktree or report the blocker.
- Perform all integration and conflict-resolution work inside the thread's existing task worktree. Do not edit, resolve conflicts, commit, switch branches, or check out local `dev` in the protected root or another workspace.
- Verify the task worktree root/branch/status, ensure all task work is committed, fetch latest `origin/dev`, record task `HEAD`, `origin/dev`, changed-file scope, validation evidence, and any changed `upstream/opencode` gitlink/sidecar proof posture before push.
- Integrate latest `origin/dev` into the task branch when needed and validate after the final integration point. If integration is not clean, investigate both lines with two high-reasoning/xhigh subagents, one for `origin/dev` and one for the task branch, then resolve from a structured plan inside the task worktree, validate, and commit the conflict-resolution result.
- Before updating remote `dev`, verify `origin/dev` is an ancestor of the finalized task branch. Update remote `dev` only by fast-forward push from the task worktree, for example `git push origin HEAD:dev`; never force-push or push the task branch itself for a bare `push it`.
- Fast-path closeout is optional and only for branches already clean, already containing current `origin/dev`, and already validated after that point. It requires an explicit `-TaskWorktree <path>` and should be launched from the protected-root script copy; if any fast-path precondition is unknown or false, integrate/revalidate first or use the native sequence.
- After a successful `origin/dev` update, inspect the protected root only for status, branch, fetch, ancestry, fast-forward eligibility, and recorded-gitlink submodule alignment. Do not switch branches or make feature/fix edits in the protected root. Use the exact protected root path, not a path inferred by trimming a worktree path.
- After remote update and root-sync review, remove the completed task worktree only after proving the task branch tip is reachable from `origin/dev`, the task worktree is clean, and unknown ignored/untracked artifacts have been classified. Deinitialize task-worktree submodules by explicitly targeting the task worktree; Windows long-path deletion is allowed only for the completed task worktree or known disposable dependency/generated artifacts after the cleanup policy checks in `docs/decisions/2026-04-28-windows-submodule-worktree-cleanup.md`.
- Prune worktree metadata after removal, delete the local task branch only after the worktree is removed and reachability is proven, and verify the protected root status/submodule state after fallback cleanup. For any non-`origin/dev` handoff, do not clean up the task worktree unless the user explicitly confirms cleanup.
- Never merge `dev` into `main` unless explicitly asked.

## Fresh Agent Start Here
Read `AGENTS.md` in full first, then use `docs/README.md` as the canonical docs reading route. For quick orientation, read `docs/architecture/current-state.md` for live repo truth and `plans/README.md` before relying on historical plans.

## Product Boundary
Treat these as locked until a durable decision record changes them:

- Primary artifact: a reusable Avalonia control that can be embedded in another app.
- Supported product boundary: a control-first ADE framework foundation built around that control plus reusable runtime/contracts.
- This repo does not ship one final canonical ADE product or one required ADE shell shape.
- Secondary starter paths: a separate one-control debug host for smoke/debug/dev-sidecar proof and a richer Zellij-parity sample host for host-owned shell composition; sample orchestration is rejected and must not be added.
- Host apps own ADE composition, workspace identity, persistence policy, approvals policy, surrounding shell UI, and business-specific workflow.
- Host apps also own integrated code editors, browsers, file viewers, and other surrounding tool surfaces.
- The control owns presentation, interaction, transcript rendering, status, and operator affordances for one active session.
- CLI clients, individual agents, and orchestration internals should stay behind black-box adapters whenever possible.
- The sample/reference starter path must stay small, replaceable, and obviously non-authoritative even though it is part of the downstream starter story.

See `docs/architecture/product-boundary.md` and `docs/reference/control-contract.md`.

## Repo Philosophy
- Treat the control-first ADE framework foundation as the supported product boundary for downstream ADE builders.
- Treat the reusable control as the anchor artifact inside that foundation.
- Treat the framework as reusable mechanisms and contracts. Hosts own business policy, shell composition, storage policy, approval policy, auth/secrets, and surrounding tools.
- Treat common ADE fundamentals such as runtime startup, streaming session UX, approvals/questions, persistence/resume, and host hookup seams as framework concerns, while leaving shell doctrine to hosts.
- Treat ADE shape as subjective and business-specific rather than as a product contract this repo should freeze.
- Treat CLI clients, individual agents, and orchestration implementations as black-box runtime concerns behind narrow session or host adapters.
- Prefer an upstream-friendly fork strategy: keep OpenCode changes as additive and minimal so future upstream updates stay mergeable.
- Avoid broad refactors to upstream OpenCode code unless a narrow additive seam cannot solve the problem.
- If OpenCode CLI/runtime hooks are needed, make them generic and platform-neutral rather than Avalonia-specific so other UI platforms could reuse them later.
- Before designing new seams, investigate whether OpenCode's beta ADE client or a related upstream branch already exposes suitable hooks.
- Prefer narrow integration APIs such as methods, callbacks, and event subscriptions over heavyweight shell abstractions.
- Support rich control capabilities inside the component when useful, but keep them optional and host-overridable rather than mandatory shell doctrine.
- Do not turn the supported product boundary into an embedded editor, browser, file-viewer, PTY terminal, or console shell.
- Treat the sample/reference starter path as downstream teaching and acceleration material that teams can evolve, including with agent-assisted customization later, without making it the canonical architecture.
- Reject changes that turn the sample host or sample engine into the de facto product.

## Subagent Defaults
- When the user explicitly asks for subagents in this repo, default to `gpt-5.5`.
- Use `xhigh` reasoning for product planning, architecture, contract design, cross-boundary or high-uncertainty bug diagnosis, agent workflow policy, repository operating policy, branch/worktree authority, completion-integrity rules, filesystem-boundary decisions, merge/cleanup procedure, and other work where weak planning would create false boundaries or expensive rewrites.
- Treat user shorthand such as `xhigh agent`, `high-reasoning agent`, or `xhigh review lane` as a request for a read-only `investigate` subagent unless the user explicitly asks for a write-capable implementation lane or names a different agent type. If the tool does not expose a reasoning selector, dispatch the `investigate` agent and state the requested `gpt-5.5`/`xhigh` intent in the prompt.
- Use `high` reasoning for normal implementation work unless the task is clearly trivial.
- If the tooling exposes explicit controls, set the model and reasoning level deliberately instead of relying on inheritance.
- Prefer `2` to `3` agents for normal parallel work.
- Use up to `6` total agents only for clearly separated, bounded tracks, unless the user explicitly requests a larger audit. For larger audits, keep lanes bounded and run them in waves instead of overloading one phase.
- Read-only subagents may share the coordinator's current repo state for audits. Write-capable parallel implementation requires separate agent threads with separate task worktrees and task branches; each branch may be temporarily broken during implementation, but each handoff must be committed/validated, incomplete, or blocked with its own ledger state.
- Keep the coordinating integration agent responsible for synthesis, durable docs, and final boundary decisions.
- Keep the coordinating integration agent responsible for the Completion Integrity Gate; subagent reports do not authorize clean completion wording by themselves.

## Foundational Workflow Policy Change Gate
- Semantic changes to agent workflow, reasoning policy, filesystem boundaries, worktree or branch authority, merge/cleanup procedure, completion integrity, or subagent dispatch policy require `2` to `3` read-only `investigate` review lanes using `gpt-5.5` with `xhigh` reasoning before implementation unless the user explicitly scopes a smaller emergency fix. Non-semantic typo, link, or formatting fixes do not require the gate.
- These review lanes are read-only by default: they may inspect repo files and git state, but they must not write files, create worktrees, update plans, run formatters, commit, push, merge, or perform cleanup.
- If required review-lane tooling is unavailable, broad foundational policy edits are blocked unless the user explicitly narrows the change as an emergency fix. Record the exception, scope, and evidence in the active plan before editing.
- Record the lane count, lane scopes, task/session identifiers when available, and synthesis notes in the active plan before implementing semantic workflow-policy changes.
- The coordinating agent owns synthesis and implementation after the read-only lanes report evidence, risks, and recommended wording. The lanes are review evidence, not authority to bypass the normal write workflow, plan, validation, or commit requirements once implementation starts.
- If the user explicitly scopes a smaller emergency fix, document that narrowed scope in the active plan or final response, keep the edit minimal, and do not treat it as broad permission to rewrite unrelated workflow policy.
- For future-consideration promotion changes, use `docs/decisions/2026-05-02-future-consideration-promotion-gate.md` and `docs/playbooks/future-consideration-promotion-gate.md`; do not let speculative items silently reshape plans or completion criteria.

## Current Repo Layout
Use `docs/architecture/repo-map.md` for the current path map. Do not create rejected paths such as `samples/OpenCodeAvalonia.SampleOrchestration` or its tests from an old canonical-layout block or future sample-host work.

## Planning Default
This default applies to write work. Pure read-only investigation or review mode follows the exception above and reports stale docs or recommended edits without mutating files unless the user asks for implementation.

Create or update a dated plan under `plans/` for nontrivial write work, durable handoff work, semantic workflow/product/contract/validation changes, upstream/runtime sidecar work, multi-agent work, merge/recovery closeout, or any task with missing manual resources, product decisions, external blockers, or bypass/fallback behavior. The plan should record assumptions, unknowns, a flat done ledger, validation and handoff expectations, and the `Manual Blocker And Bypass Ledger`; if manual QA is validation evidence, record the explicit checkpoint from `docs/decisions/2026-04-28-manual-qa-acceptance-checkpoints.md`.

Small mechanical multi-file edits that do not change semantics, commands, workflow policy, public contracts, validation requirements, build/test files, runtime behavior, sidecar expectations, or product boundaries do not require a dated plan or blocker ledger. They still require the assigned task worktree, scoped diff review, appropriate validation, safe local commit, and completion-integrity audit.

Any plan that claims OpenCode CLI/TUI parity must include a short parity-intake section before implementation, naming the upstream route/event/source of truth, the normalized OpenCodeAvalonia contract, the capability/toggle gate, the app/TUI code that must not be copied, and the tests that prove delegation rather than porting.

When more than one task worktree or agent is active, keep a flat checklist in the active dated plan with:

- status
- owner
- file scope
- deliverable
- verification
- blocker
- done-when
- manual decision/resource need
- bypass/fallback used or proposed
- user confirmation state

Do not leave important multi-agent state only in chat.

Historical plans are execution records, not workflow authority. If an older plan uses pre-worktree owner labels, follow the current worktree-first workflow instead.

## Dispatch Prompt Standard
Sub-agent prompts are procedural scaffolding, not new product authority. Prompts should point to durable files rather than copying detailed plans, findings, acceptance criteria, or product decisions into the prompt body; the referenced files are the authority.

Every real dispatch names the mode and owned scope, tells the assignee to read `AGENTS.md` in full, points to current authority docs, assigns one bounded work unit, requires evidence/blocker/risk reporting, and forbids clean completion wording unless the owned unit is actually implemented, validated, documented, safely handed off, explicitly out of scope, and free of unresolved blocker/bypass rows.

Read-only dispatches must explicitly forbid mutation, including fetch/build/test/restore/submodule init/sidecar setup/worktree creation/plan or docs edits/staging/commit/push/merge/cleanup, and must not require a task worktree, plan, ledger update, docs update, validation-for-commit, or commit. Write dispatches must require the thread's assigned exclusive task worktree from fetched `origin/dev`, prohibit protected-root/other-workspace/direct-`main`/`dev` edits and out-of-repo mutation, scope plan/ledger ceremony to the planning default above, require honest validation and local task-branch commit for completed work, and preserve the final one-sentence state-line rule.

Use the split read-only and write templates in `docs/playbooks/agent-dispatch-prompt-standard.md` for concrete prompt text.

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
- Multiple compatible built-in controls in one host process now share one validated custom sidecar automatically through `OpenCodeAvalonia.Runtime`; each control still presents one active session and hosts still own tabs, panes, and navigation.
- Do not embed code editors, browsers, or general file viewers into the supported control boundary.
- Do not embed PTY terminal/WebSocket UI or a general console surface into the supported control boundary; `!` remains one-shot runtime-owned shell execution.
- Transcript rendering must stay high-performance: prefer virtualization, bounded caches, and compaction-aware rendering so long sessions do not blow up memory.
- Transcript visual density is a core guardrail: reason about spacing in lines of text, keep collapsed operational affordances as compact rows instead of container-like cards, minimize bubble padding and inter-block gaps where readability allows, and tighten horizontal spacing proportionally so the control remains beautiful and modern rather than lopsided or console-like.
- Prefer styled properties, resource keys, and template hooks over host-side template forks for routine theming.
- Include obvious accessibility affordances when touching UI, such as automation names, keyboard reachability, visible focus behavior, and non-hover alternatives for required actions. Formal accessibility validation is a later post-RC pass unless a current plan explicitly opts in.
- First slice should support one control instance bound to one active session with one active run.

## Sample Orchestration Rules
- Do not create a sample orchestration layer.
- Do not create `samples/OpenCodeAvalonia.SampleOrchestration`, a matching test project, or any shared sample orchestration engine.
- If DebugHost and SampleHost repeat runtime/session/control integration code, treat that as evidence to improve `src/OpenCodeAvalonia.Runtime`, `src/OpenCodeAvalonia.Core`, or `src/OpenCodeAvalonia.Controls`, not as a reason to add a sample layer.
- Shared sample code is allowed only for sample-shell/demo convenience such as sample CLI parsing, debug log display, demo panel models, or Zellij sample layout loading.
- A sample engine, if ever explicitly promoted, must teach one readable sample-shell flow only, stay tiny and replaceable, and not become the authoritative framework architecture.
- Treat any sample engine as illustrative starter glue code, not as the supported downstream integration model by itself.
- The sample host should open URLs, files, and editor targets through the operating system or host callbacks rather than embedding those surfaces.
- Approvals and questions should be host-mediated by default.
- In the supported v1 black-box path, built-in OpenCode tool execution remains runtime-owned; samples may show tool activity visibility and approval boundaries, but must not imply a normalized host tool override/control seam until that seam is explicitly implemented.
- Do not let the sample force invasive upstream runtime changes if a narrower adapter or hook will do.
- If sample convenience conflicts with the reusable control boundary, the control boundary wins.
- Do not let sample-only types leak into product assemblies.

## Validation Expectations
Use `docs/playbooks/test-selection.md` as the command-selection authority and `docs/playbooks/docs-maintenance.md` for docs-only validation.

- Read-only investigations do not run build/test/restore or other commands that write outputs.
- Docs-only changes use docs-maintenance checks; semantic workflow-policy docs changes also require the foundational xhigh review gate above, and script changes require parser checks. Product tests are not applicable when product code/contracts/build/test/runtime behavior are untouched.
- Normal code changes build when appropriate, run `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"`, rerun every failed test by exact name after fixing it, and run the matching `Risk=<area>` slow group or exact slow test when touched code can affect a tagged risk area.
- Full `dotnet test OpenCodeAvalonia.sln` is for broad/shared infrastructure changes, multiple slow-risk areas, release evidence, or explicit user request; do not treat it as the default iteration command.
- Runtime route/event/sidecar claims require live proof against the repo-selected current-RID custom sidecar path or explicit capability-gated/fail-closed behavior.
- Set tool timeouts with the measured guidance in `docs/playbooks/test-selection.md`; report validation exactly as passed, failed, timed out, not run, blocked, or not applicable.

## Update Guidance
- Update `docs/architecture/current-state.md` when live repo truth changes.
- Update `docs/architecture/product-boundary.md` when product-vs-sample boundaries change.
- Update `docs/reference/control-contract.md` when public control inputs, outputs, or lifecycle rules change.
- Update `docs/architecture/repo-map.md` when paths or project layout change.
- Add a decision note under `docs/decisions/` when a change should become durable repo policy.
