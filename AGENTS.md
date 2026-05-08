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

## Current Repo Truth
- This repo was initially bootstrapped with docs, planning, and agent setup first; current implementation truth lives in `docs/architecture/current-state.md` and current plan routing lives in `plans/README.md`.
- The first five implementation steps are now landed: solution and first-wave projects, minimum core contracts, a thin runtime smoke path, and the baseline `OpenCodeControl` plus thin rich surfaces.
- A forked upstream OpenCode research repo is now attached locally under `upstream/opencode`.
- Step 1 upstream research is complete and captured in `docs/architecture/upstream-opencode-investigation.md`.
- DayTrading, BurnWindow, and PnL-Drive were source inspirations for planning discipline, wayfinding, and Avalonia-oriented docs. Their useful philosophy is incorporated here, but this repo's checked-in docs and decisions supersede external sibling repo behavior.
- The durable product boundary is captured in `docs/architecture/product-boundary.md`.
- The repo is now publicly positioned as a control-first ADE framework foundation while still rejecting one final canonical ADE shell shape.
- The repo root now includes an MIT `LICENSE`, and `README.md` is expected to stay aligned with live implementation truth.
- The broader implementation roadmap remains `plans/2026-04-22-opencode-avalonia-control-first-plan.md`.
- The completed execution record for the first five implementation steps lives in `plans/2026-04-22-first-five-implementation-lock-plan.md`.
- The older remaining-work execution record lives in `plans/2026-04-22-post-workpiece-3-rebaseline-plan.md`; current gap routing is through the latest post-route gap plan and plan index.
- The focused pre-host hardening pass is complete and recorded in `plans/2026-04-23-pre-host-integration-hardening-plan.md`.
- The upcoming sample/reference implementation is governed by `plans/2026-04-23-reference-integration-slice-design-plan.md`.
- The composer runtime command seam and OpenCode power-user UI roadmap are recorded in `plans/2026-04-24-composer-runtime-command-seam-plan.md`; build/plan is treated as primary-agent selection, and future `@`, `/`, and `!` composer affordances must use normalized runtime contracts rather than upstream TUI/app shell code.
- The completed first power-user control roadmap lives in `plans/2026-04-25-power-user-control-roadmap-plan.md`; it covers reusable control plus sample-host proof work after composer parity landed.
- The confirmed-gap closure record lives in `plans/2026-04-25-confirmed-gap-closure-plan.md`; it is historical after the unified/remediation/post-route records.
- The selected power-user follow-up replan now lives in `plans/2026-04-25-selected-power-user-follow-up-plan.md`; most selected reusable-control items are implemented through the unified and remediation records, while prompt-to-output work-span collapse remains blocked until deterministic runtime/upstream boundaries exist.
- The unified power-user/parity completion plan now lives in `plans/2026-04-25-unified-power-user-parity-completion-plan.md`; it is the integrated execution record for the confirmed-gap closure, residual CLI UI parity, selected power-user follow-up, and transcript message-group layout work without duplicate implementation.
- The post-implementation six-lane gap audit and remediation plan now lives in `plans/2026-04-25-unified-parity-gap-remediation-plan.md`; it records the completed correction of verified unified-parity gaps, especially the transcript rail/bracket visual redesign, transcript role/action cleanup, focused proof-test coverage, and docs/status reconciliation.
- The completed tight transcript/tool density work unit lives in `plans/2026-04-26-tight-transcript-tools-and-density-plan.md`; it locks dense transcript spacing as a core control guardrail, scopes collapsed tool details as one-line rows with expanded labeled group-box-style bubbles, records backend-aligned compaction as a `Compacted - <summary preview>` separator, and completed the required short xhigh multi-subagent density investigation.
- The isolated compaction collapse summary UI work unit is now implemented and recorded in `plans/2026-04-26-compaction-collapse-summary-ui-plan.md`; it promotes compaction-bearing work-span collapse into deterministic summary facts, expandable `Working` and `Compacted - <summary preview>` rows, safe replay-metadata fallback for unmarked overflow prompts, and snapshot preservation for future restored sessions with raw fallback for incomplete facts.
- The verticality implementation record lives in `plans/2026-04-26-verticality-design-lock-plan.md`; the remaining verticality closure is now implemented and recorded in `plans/2026-04-26-remaining-verticality-closure-plan.md`, covering diagnostics disclosure behavior/proof, broad spacing tokenization, preservation of working/compaction original-message disclosure UI, and automated desktop/narrow layout assertions; the follow-up diagnostics hover popup stability correction lives in `plans/2026-04-26-diagnostics-hover-popup-stability-plan.md`.
- The focused working-block original-detail correction now lives in `plans/2026-04-26-working-block-original-detail-plan.md`; expanded deterministic `Working` rows must reveal original hidden transcript messages and nested tool details rather than summary-only rows while preserving the existing collapsed working-row placement.
- The focused working-collapse UI restoration now lives in `plans/2026-04-26-working-collapse-original-ui-restoration-plan.md`; expanded `Working` and `Compacted - <summary preview>` rows are disclosure-only and must reveal original transcript message groups with the normal brackets, blocks, tool details, footer actions, diagnostics, and open/copy affordances instead of an overarching detail bubble or alternate summary UI.
- The test timeout/timing policy now lives in `docs/playbooks/test-selection.md` and is recorded in `plans/2026-04-26-test-timeout-and-timing-plan.md`; slow/broad test commands need wide tool timeouts based on measured command class, and `scripts/dotnet-test-measured.ps1` is available when agents want elapsed-time output without extra ceremony.
- Normal write work now follows the worktree-first, branch-authority workflow captured below and locked by `docs/decisions/2026-04-23-worktree-branch-authority.md`. Task worktrees for this repo must be created under `C:\Users\operator\source\repos\worktrees`.
- Worktree creation checks must target the exact task-worktree parent `C:\Users\operator\source\repos\worktrees`; agents must not request, read, list, or otherwise probe the parent repository container `C:\Users\operator\source\repos` merely to create or verify a task worktree.
- The no-out-of-repo-write boundary is now locked by `docs/decisions/2026-04-27-no-out-of-repo-writes.md`: agents must not create, edit, delete, move, format, or otherwise mutate files outside this repo's authorized checkout or the current thread's assigned task worktree, even if the user asks or says they authorize it. If requested work genuinely needs external-file mutation, the agent must stop, name the blocker as a real problem, and provide a prompt for a separate outside-repo agent or operator instead of doing the write.
- Remote `dev` is the integration authority. The protected root checkout is expected to stay on local `dev`, task worktrees branch from fetched `origin/dev`, task branches are committed locally by default, task branches are not pushed to the server, and authorized merge-to-dev work closes by updating `origin/dev`, reviewing/root-syncing the clean root checkout when allowed, synchronizing initialized submodules to changed recorded gitlinks, then removing the completed task worktree. If the user says `push it` with no other context after an agent has committed work on a task branch, treat that as authorization to run the normal merge-to-`origin/dev` procedure, not as permission to push the task branch itself.
- The protected root checkout path for this repo is `C:\Users\operator\source\repos\OpenCodeAvalonia`; post-merge root sync must use that exact checkout path or a verified `git rev-parse --show-toplevel` result from an already-authorized checkout, never the parent `C:\Users\operator\source\repos` directory inferred from a task worktree path.
- Requests to update upstream OpenCode are still OpenCodeAvalonia write tasks. They require this repo's assigned task worktree, and any upstream source edit uses the `upstream/opencode` submodule checkout initialized inside that task worktree as the second workspace; the update is not complete until this repo's task branch commits the submodule gitlink plus docs/plan notes. This policy is locked by `docs/decisions/2026-04-24-upstream-opencode-update-workspace-policy.md`.
- Upstream OpenCode source work now has a standing submodule-publication process locked by `docs/decisions/2026-04-28-upstream-submodule-task-branch-publication.md`: agents should treat `upstream/opencode` changes as normal supported implementation work when needed, may push safe task-scoped `avalonia/...` branches from that submodule checkout to `Simoyd/opencode` solely for gitlink fetchability, must keep the parent OpenCodeAvalonia task branch local unless normal merge-to-`origin/dev` is requested, and must report any publication or artifact boundary failure with the documented failure ledger instead of avoiding the upstream change.
- Upstream source changes that product runtime code depends on require runnable artifact intake. The source submodule commit and parent gitlink are not enough: the supported sidecar artifact must be updated/proven to contain the change, or the feature must be disabled/capability-gated for sidecars that lack it. This policy is locked by `docs/decisions/2026-04-27-upstream-runtime-artifact-intake-gate.md`.
- The debug-host development loop is now one-step and sidecar-aware: `dotnet run --project samples/OpenCodeAvalonia.DebugHost` builds DebugHost, and the DebugHost Debug build target calls `scripts/ensure-opencode-dev-sidecar.ps1` to initialize or verify repo-recorded `upstream/opencode`, smartly build or refresh the current-RID forked OpenCode sidecar when missing or stale, cache it under ignored `artifacts/opencode-sidecars/dev/`, copy it into the app-local `runtimes/<rid>/native` layout, write provenance stamps, and fail loudly when required build tools are unavailable. This dev-loop policy is locked by `docs/decisions/2026-04-27-one-step-dev-sidecar-workflow.md`; the built-in resolver now treats that custom fork sidecar as the only supported sidecar family.
- The two previously preserved external sidecar paths recorded in `plans/2026-04-27-sidecar-external-path-cleanup-lock-plan.md` are no longer handoff locations or product artifacts. On 2026-04-27, cleanup commands checked both exact paths and found them already absent: `C:\Users\operator\source\repos\worktrees\OpenCodeAvalonia-sidecar-artifacts-1.14.24-avalonia.20260427.1` and `C:\Users\operator\AppData\Local\OpenCodeAvalonia\runtime-sidecars`.
- The supported built-in sidecar path is custom-only and repo-selected-version-only. Official `anomalyco/opencode` sidecars, old official runtime caches, ambient `PATH` executables, and arbitrary `1.14.24-avalonia.*` suffixes are not supported fallbacks; startup must fail closed unless a sidecar reports the selected release identity `1.14.24-avalonia.20260427.1` or the selected dev identity `1.14.24-avalonia.dev`, and selected dev sidecars require matching repo provenance stamps. The policy is locked by `docs/decisions/2026-04-27-custom-sidecar-only-runtime-policy.md` and narrowed by `docs/decisions/2026-05-03-repo-sidecar-version-lock-policy.md`.
- Runtime sidecar support is now 1:1 version-locked by `docs/decisions/2026-05-03-repo-sidecar-version-lock-policy.md`: one OpenCodeAvalonia repo version supports one repo-selected custom sidecar identity, proof happens through source research plus dev/live validation of that custom sidecar, and runtime must not add dynamic sidecar-version negotiation or fallback layers for arbitrary custom/standalone sidecars.
- First RC is single/current-RID only for sidecar support. Existing RID-aware resolver/provenance seams remain for future packaging, but agents must not build, publish, validate, or claim a complete multi-RID sidecar matrix for first RC. This is locked by `docs/decisions/2026-04-28-first-rc-current-rid-sidecar-scope.md`.
- Same-workspace and cross-workspace shared app/process sidecar leasing plus failed-startup lease cleanup, manager-owned `/global/event` demux/fanout, coherent `/provider`/`/agent`/`/command` bootstrap facts, and route-backed session catalog/navigation facts are implemented for the built-in runtime path and remain governed by `docs/decisions/2026-05-03-shared-app-process-sidecar-topology.md`: compatible built-in sessions with `ServerEndpoint == null` use an automatic runtime-owned reference-counted lease over the repo-selected custom sidecar, release partially acquired leases when startup fails before a session is returned, subscribe to one manager-owned global event stream per lease key/process, share runtime bootstrap facts while keeping per-session overlays isolated, expose workspace-scoped session catalog APIs through `GET /session`, `GET /session/{id}`, and `GET /session/{id}/children`, raise catalog invalidation from same-directory global session events even without an active session after catalog route support is proven, and fail closed for direct child-listing calls when `/children` is missing while preserving transcript-discovered child refs during active refresh. This does not implement public sidecar manager/event/bootstrap APIs, dynamic sidecar negotiation, control-owned routing/catalog UI, or broader shared-topology safety claims; those require later parity work and proof.
- Sidecar startup and connection security is now governed by `docs/decisions/2026-05-04-sidecar-startup-connection-security.md`: built-in launched sidecars are loopback-only with exact hostname allowlist `127.0.0.1`, `localhost`, and `::1`, use generated internal Basic auth through `OPENCODE_SERVER_USERNAME`/`OPENCODE_SERVER_PASSWORD`, carry that auth on built-in HTTP requests and manager-owned `/global/event`, validate reported built-in endpoints before use, fail closed on unauthorized responses without unauthenticated retry, and keep advanced `ServerEndpoint` as a host-owned external-server trust boundary with URI-shape validation only. The generated-credential guardrail applies to OpenCodeAvalonia-owned public contracts/APIs, lease identity, resolver/provenance metadata, startup/transport exception text, explicit runtime diagnostics/logs, and OpenCodeAvalonia-owned snapshot metadata; inherited environment visibility inside upstream-owned sidecar shell/tool/plugin execution remains OpenCode Desktop-equivalent runtime behavior rather than an OpenCodeAvalonia RC blocker by itself.
- Desktop parity seam posture is locked by `docs/decisions/2026-05-03-desktop-parity-seam-decisions.md` and summarized in `docs/reference/desktop-parity-seams.md`: pursue parity at the HTTP/SSE runtime seam and shared sidecar topology, do not port Tauri/Electron native IPC, and keep PTY terminal/WebSocket UI outside the reusable control boundary with editors, browsers, and file viewers.
- First-release Desktop/CLI parity scope is locked by `plans/2026-05-03-first-release-desktop-parity-scope-plan.md` and narrowed by `plans/2026-05-07-provider-boundary-samplehost-evidence-plan.md`: current parity work should focus on the reusable operator control/runtime foundation, especially custom current-RID sidecar truth, shared sidecar readiness before multi-control claims, manager-owned event fanout, one-active-session lifecycle, session/subagent navigation facts, approvals/questions/permissions, tool/action visibility, current composer affordances, provider/account boundary audit, snapshot truth, and fail-closed validation. Provider credentials stay OpenCode/provider-owned by default; OpenCodeAvalonia consumes OpenCode-owned provider/model facts and adds optional non-secret pass-through/status seams only if a concrete host-framework need is explicitly promoted. The same plan separates non-first-release items into locked-out product/control features, host-owned responsibilities, and deferred OpenCodeAvalonia work; do not collapse those buckets back into one generic advanced/deferred list.
- The first-release parity implementation sequence is `plans/2026-05-03-first-release-parity-implementation-plan.md`, with final Work Unit 1-5 gap closure recorded in `plans/2026-05-03-wu1-5-final-gap-closure-plan.md`: execute the remaining plan sequentially from safety semantics through Windows/current-RID live validation, and do not introduce temporary product interfaces, placeholder managers, fake capability rows, sample-only runtime managers, fake product behavior, or dynamic sidecar-version negotiation. Test fakes are allowed only as supplemental validation tools and do not replace proof against the repo-selected custom sidecar or explicit fail-closed behavior for not-yet-landed repo sidecar seams.
- The pre-RC priority order after WU1-5 is locked by `plans/2026-05-03-rc-prioritization-plan.md`: broad parity/safety research, runtime session-runner foundation, cross-workspace shared sidecar isolation merged with WU6 safety, sidecar startup/connection security, layout-aware transcript bottom-follow fix/proof, and the early no-workaround Zellij-parity SampleHost shell proof are implemented on the current RC integration route. The optimized route now continues with post-SampleHost WU7/WU10 operator parity, WU9 provider/account boundary audit, WU8 snapshot/recovery truth, early and post-parity smoke, final SampleHost reproof/hardening, polish, WU11 Windows/current-RID validation, and RC packaging/evidence. The early SampleHost proof must not be treated as evidence that WU7/WU8/WU9/WU10/WU11 behavior is done: sample-owned layout/tabs/panes stay under `samples/`, reusable lifecycle/session/control gaps move under `src/`, and unproven provider/account, recovery, tool/action, composer/fork, pane off, and final live-validation claims stay deferred to their owning work units.
- The richer Zellij-parity sample host now lives at `samples/OpenCodeAvalonia.ZellijSampleHost` with tests under `tests/OpenCodeAvalonia.ZellijSampleHost.Tests`, while `SampleOrchestration` remains rejected. The sample host demonstrates host-owned Zellij-style layout/pane composition around real `OpenCodeControl` instances, including sample-owned dynamic pane add and hold-to-close visible pane removal for layout testing, but must not move shell/layout/editor/browser/terminal/provider/tool-policy ownership into `OpenCodeControl` or product contracts. Pane archive/retention remains staged future sample/runtime work, not current runtime archive/delete behavior.
- Advanced samples and implementer playbooks are the selected sustainability model for niche ADE-builder extension patterns: product-supported wrappers stay limited to the reusable operator/runtime foundation, host-shell/settings examples remain illustrative, and obscure OpenCode route families are downstream-owned unless explicitly promoted into typed runtime contracts. Do not create `SampleOrchestration`, expose managed built-in sidecar endpoint/auth/process internals, or imply a permanent one-to-one wrapper commitment for every OpenCode API.
- The context-byte feature direction is implemented through visible conversation/history context. The sample/debug button calls the normalized visible-context contract and uses the OpenCode message route with `PromptInput.noReply = true`; it does not edit the composer, stage hidden provider-only context, or start an assistant run. That route is now exercised through the custom sidecar path rather than as a reason to accept official sidecars.
- The latest deduplication/deknot/code-reduction options plan lives in `plans/2026-04-27-code-reduction-deknot-options-plan.md`; the authoritative `/turns` turn/work-boundary seam is now landed for the current-RID dev slice, and remaining route-first upstream/runtime seam work should prioritize capability snapshots and tool display descriptors before low-impact cleanup when the goal is maximum code reduction. Composer route-first polish is narrower after the 2026-05-03 parity lock: keep the current C# composer resolver for current text/attachment/mention/runtime-command/runtime-action/`/new`/`!` parity, promote generic upstream compose resolution only if richer file-range/comment/context semantics become current scope, and treat deeper command preview/resolution as polish rather than a current parity blocker. Session-scoped event cursor replay is no longer retained as an OpenCodeAvalonia-owned roadmap item; the implemented transport posture is best-effort session-filtered SSE plus local filtering, refresh/reconciliation, and polling fallback unless upstream independently ships a stable replay capability in the future.
- The latest locked-in but incomplete non-reduction work plan lives in `plans/2026-04-27-locked-in-incomplete-work-plan.md`; it tracks provider-only staged-context sidecar artifact posture, real compaction/snapshot proof, release readiness, sample/reference truth, advanced host-session compatibility, host interface API minimization, host command/tool boundary posture, accessibility criteria, and compatibility/versioning guidance as historical/future routing. The current post-route/reduction plan hard-descopes CI/release, non-Windows, speech, and stable API minimization; provider-overflow proof is later user/manual live compaction proof, formal accessibility validation is post-RC, and sample starter polish is later.
- The post-route-boundary implementation gap check now lives in `plans/2026-04-28-post-route-boundary-gap-check-plan.md`; it records that the authoritative `/turns` turn/work-boundary seam is closed for the current-RID dev slice, and the first-release Work Unit 5 route-backed session lifecycle/catalog/navigation slice is now implemented under `plans/2026-05-03-first-release-parity-implementation-plan.md`. Tool display descriptors, compaction snapshot proof, Windows/current-RID validation coverage, and historical-plan cleanup remain current engineering gaps. Composer route-first work is not a current parity blocker unless richer file-range/comment/context compose semantics are explicitly promoted; command preview/resolution is future polish. Release-grade sidecar readiness, CI/release, non-Windows, speech, and stable API minimization are hard-descoped from that current plan unless a future plan explicitly opts in; provider-overflow proof is not required for current route-backed compaction snapshot tests. The earlier pre-route gap view remains at `plans/2026-04-28-implementation-gap-check-plan.md`, and the reusable prompt pattern is documented in `docs/playbooks/implementation-gap-check-skill.md`.
- Accessibility remains a repo value and control-quality expectation, but formal accessibility validation is deferred until after first RC; agents should still include obvious accessibility improvements when adjacent to touched UI. This is locked by `docs/decisions/2026-04-28-accessibility-post-rc-validation-policy.md`.
- The repo-wide docs optimization record now lives in `plans/2026-04-28-repo-wide-docs-optimization-plan.md`; `docs/architecture/current-state.md` is intentionally a short current-truth dashboard, `docs/architecture/repo-map.md` is path wayfinding only, and `plans/README.md` owns current plan routing plus high-risk historical-plan warnings.
- Manual decisions, unavailable resources, policy blockers, and bypass/fallback behavior must now be recorded in the active plan's `Manual Blocker And Bypass Ledger` for every nontrivial write or durable handoff work unit. Read-only investigations report recommended ledger rows in the response instead of creating a plan. This is locked by `docs/decisions/2026-04-28-manual-blocker-and-bypass-ledger.md` and implemented through `plans/2026-04-28-manual-blocker-and-parallel-workflow-plan.md`.
- User manual QA can be accepted as validation evidence only through an explicit manual QA acceptance checkpoint that names the claim, covered scope, uncovered scope, and asks for direct user acceptance. This is locked by `docs/decisions/2026-04-28-manual-qa-acceptance-checkpoints.md`; agents must not infer acceptance from casual mentions, and must not keep defensive fallback code solely because they personally lack provider/runtime access after scoped manual QA is accepted.
- Windows task-worktree cleanup with initialized `upstream/opencode` submodules and Bun `node_modules` requires the safe sequence in `docs/decisions/2026-04-28-windows-submodule-worktree-cleanup.md`: cleanup and Git operations must target the completed task worktree, not the protected root checkout, and repo-local scripts may coordinate the flow only when they pass explicit `git -C <task-worktree>` targets for task-worktree operations. Long-path-safe deletion is allowed only for the already-merged task worktree after reachability and cleanliness checks.
- Routine worktree, commit, upstream submodule publication, and merge-to-`origin/dev` operations now have repo-local workflow scripts. Use `docs/playbooks/agent-workflow-scripts.md` and `docs/decisions/2026-04-28-agent-workflow-scripts.md`; script blockers are authoritative process blockers to report or fix, not prompts to bypass the workflow manually. `scripts/agent-merge-to-dev-fastpath.ps1` is allowed only for already-clean, already-integrated, already-validated task branches with explicit prior-validation evidence; otherwise use the full merge script. For fast-path closeout, run the protected-root script copy from the protected-root working directory and pass `-TaskWorktree <task-worktree>` so cleanup does not try to remove the executing script file or the process current directory.
- Final responses after branch, worktree, commit, push, merge, or blocked write work must end with one single-sentence state line that tells the user the quality/state and where the work currently lives.
- Completion integrity is now a locked repo workflow requirement: agents must audit requested scope before reporting completion, and incomplete requested work, stale docs, missing required validation, or missing safe handoff must be reported as incomplete or blocked rather than as `No problems`.
- The 2026-05-01 philosophy/workflow hardening pass confirms this newer repo supersedes the previous repos as authority while preserving DayTrading's evidence discipline, PnL-Drive's Avalonia/UI validation habits, and online agent-workflow guidance around isolated worktrees, bounded read-only lanes, explicit validation evidence, and compact critical instructions.
- The future-consideration promotion gate is locked by `docs/decisions/2026-05-02-future-consideration-promotion-gate.md` and routed through `docs/playbooks/future-consideration-promotion-gate.md`: future/deferred/speculative/transient items are not current obligations unless explicitly promoted.
- The debug-host/Zellij-sample-host split is locked by `docs/decisions/2026-05-02-debug-host-and-zellij-sample-host-split.md`: the one-control debug/proof implementation is now `samples/OpenCodeAvalonia.DebugHost`, richer public sample-host work is now pre-RC Zellij-parity sample/starter scope, and `SampleOrchestration` must not be created.
- The sample common-code boundary is locked by `docs/decisions/2026-05-02-sample-common-code-product-boundary.md`, and `SampleOrchestration` is rejected by `docs/decisions/2026-05-02-sample-orchestration-rejected.md`: duplicated runtime/session/control integration belongs under `src/`, not a sample orchestration layer; shared sample code is allowed only for sample-shell/demo convenience inside sample-host projects.
- Agent-only docs optimization routes agents through `docs/README.md`, `docs/decisions/README.md`, and `docs/reference/transcript-projection.md`; avoid duplicating long current-behavior paragraphs across front-door docs when one authoritative reference can own the detail.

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

12. Manual blockers and bypasses must be durable for nontrivial write or durable handoff work.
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
- Prefer `scripts/agent-start-task-worktree.ps1 -TaskSlug <slug>` from the protected root checkout for task-worktree creation so the exact parent, branch name, fetch, base ref, and clean-state checks run consistently. The script must not be used from an existing task worktree to create a second sibling task worktree.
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
- Prefer `scripts/agent-commit-task.ps1` for local task-branch commits after reviewing status/diff; it applies root/branch/conflict/staged-secret-name guards and prints the commit/worktree summary agents must report.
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
Every nontrivial active plan for write or durable handoff work must include this table, even when clear:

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

- Prefer `scripts/agent-merge-to-dev.ps1` for the safe-path closeout. It performs the standard preflight, optional `origin/dev` integration, changed-gitlink reachability check, validation or explicit prior-validation evidence capture, fast-forward push to `origin/dev`, protected-root sync when safe, task-worktree cleanup, worktree prune, and local task-branch deletion. If the task branch is already clean, already contains current `origin/dev`, and validation already ran after that integration point, `scripts/agent-merge-to-dev-fastpath.ps1 -PriorValidationEvidence "<evidence>"` may be used for a shorter prepared-branch closeout; it never auto-integrates or validates and must block with resume instructions when preconditions fail. For fast-path closeout, run the protected-root script copy from the protected-root working directory and pass the task path explicitly, for example `& "C:\Users\operator\source\repos\OpenCodeAvalonia\scripts\agent-merge-to-dev-fastpath.ps1" -TaskWorktree "<task-worktree>" ...`, so Windows cleanup does not have to remove the script file currently being executed or the process current directory. If either script reports `[agent-workflow:blocked]`, stop, record the stage/reason/details, and fix or report the blocker instead of bypassing the guard manually.

- Perform merge and conflict-resolution work from inside the thread's existing task worktree.
- Do not edit, patch, resolve conflicts, or commit from the root checkout.
- Do not check out local `dev` in the task worktree and do not switch branches in the root checkout or another workspace.
- Verify task worktree location first with `git rev-parse --show-toplevel`, `git branch --show-current`, and `git status --short`.
- Ensure all task work is committed before merging.
- Fetch the latest remote refs for `origin/dev`.
- Merge or rebase the latest `origin/dev` into the task branch first if needed, resolving conflicts inside the task worktree and committing the integration result after validation.
- If the integration is not clean, investigate both lines with two high-reasoning subagents: one for `origin/dev`, one for the task branch.
- Have the subagents summarize intent, changed files, behavioral risks, and likely conflict causes.
- Create a structured conflict-resolution plan from those findings.
- Implement the plan in the task worktree, run verification, and commit the conflict-resolution result.
- Before updating remote `dev`, verify `origin/dev` is an ancestor of the finalized task branch, such as with `git merge-base --is-ancestor origin/dev HEAD`. If it is not, fetch again and reintegrate; do not force-push or overwrite remote `dev`.
- Update remote `dev` from inside the task worktree only by fast-forward push of the finalized task branch to `origin/dev`, for example `git push origin HEAD:dev`.
- Do not push the task branch itself to the server as part of this flow.
- Auto-complete the remote `dev` update only if verification passes, `origin/dev` is an ancestor of the finalized task branch, and confidence is high.
- Stop and report only if there are significant problems, failing verification, risky deletions, or unresolved uncertainty.
- After a successful update to remote `dev`, report the final remote `dev` commit hash.
- After a successful update to remote `dev`, inspect the root checkout only with status, branch, fetch, ancestry, fast-forward checks, and submodule working-tree synchronization to the recorded gitlinks when needed. Do not switch branches or make feature/fix edits in the root checkout.
- For root-checkout inspection, use the exact protected root checkout path from the environment or this file (`C:\Users\operator\source\repos\OpenCodeAvalonia` in the current setup). Do not derive this path by trimming a task worktree path, and never target the parent repo container `C:\Users\operator\source\repos`.
- If the root checkout is clean, already on local `dev`, and local `dev` is an ancestor of `origin/dev` such as verified with `git merge-base --is-ancestor dev origin/dev`, fast-forward local `dev` to the latest `origin/dev`.
- After fast-forwarding the protected root, if `git submodule status` or `git status` shows an initialized submodule working tree out of sync with the recorded parent gitlink, run `git submodule update --init <path>` for the changed submodule path so the root checkout actually matches the pushed commit. This is an allowed root-sync operation only for recorded gitlink alignment; do not edit submodule source, switch submodule branches, resolve conflicts, or commit from the root checkout.
- If the root checkout is dirty, not on local `dev`, or local `dev` is not an ancestor of `origin/dev`, do not touch it. Report that remote `dev` was updated but the root checkout was not fast-forwarded, including the exact branch/status/divergence state.
- After the remote `origin/dev` update and root checkout review/sync decision are complete, close the completed task workspace by removing the thread's task worktree. This cleanup is part of an authorized merge-to-dev flow, not a separate optional step.
- Before removing the task worktree, verify there are no uncommitted changes in that worktree and that the finalized task branch commit is reachable from `origin/dev`. If either check fails, do not remove the worktree; stop and report the exact blocker.
- If the completed task worktree has an initialized `upstream/opencode` submodule, perform task-worktree submodule cleanup against the task worktree path, such as `git -C <task-worktree> submodule deinit -f -- upstream/opencode`; do not run task-worktree submodule cleanup with the protected root checkout as the Git target because it can disturb root submodule registration.
- Repo-local closeout scripts may coordinate cleanup from an allowed checkout only when every task-worktree Git operation is explicitly targeted at the completed task worktree, for example with `git -C <task-worktree>`.
- On Windows, if `upstream/opencode/node_modules` or other initialized submodule content prevents normal `git worktree remove`, first confirm the task branch tip is reachable from `origin/dev` and the task worktree has no uncommitted parent or tracked submodule source changes, then remove only the completed task worktree or its dependency tree with a long-path-safe command such as `cmd /c rmdir /s /q "\\?\<task-worktree>"`; this does not authorize deleting global package caches, user-profile folders, sibling repos, runtime sidecar caches, manually preserved artifacts, or another agent's worktree.
- After removing the task worktree, run the appropriate Git worktree prune or list check so stale worktree metadata is not left behind.
- Deleting the local task branch is allowed only after the task worktree is removed and the task branch tip is confirmed reachable from `origin/dev`; otherwise leave the branch and report why.
- After any fallback submodule/worktree cleanup, verify the protected root checkout's `git status --short` and `git submodule status` for changed gitlinks; if root submodule registration or checkout state was disturbed during cleanup, restore recorded-gitlink alignment with `git submodule update --init <path>` from the protected root checkout and report that recovery.
- For any handoff other than merge back to remote `origin/dev`, including an explicit merge to another target, an explicitly branch-targeted task-branch push, a local-only handoff, or an ambiguous merge request, do not clean up the task worktree unless the user explicitly confirms cleanup. In that case, ask for cleanup confirmation when needed and explicitly say that the task worktree has not been cleaned up.
- Never merge `dev` into `main` unless explicitly asked.

## Fresh Agent Start Here
Read these in order when getting oriented:

1. `AGENTS.md`
2. `docs/README.md`
3. `docs/architecture/current-state.md`
4. `docs/architecture/product-boundary.md`
5. `docs/reference/control-contract.md`
6. `docs/reference/desktop-parity-seams.md`
7. `docs/architecture/repo-map.md`
8. `docs/architecture/upstream-opencode-investigation.md`
9. `plans/README.md`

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
Before any multi-file write task or any task that changes product boundaries:

This default applies to write work. Pure read-only investigation or review mode follows the exception above and reports stale docs or recommended edits without mutating files unless the user asks for implementation.

1. enter the thread's assigned exclusive task worktree, or fetch and create one under `C:\Users\operator\source\repos\worktrees` from `origin/dev` only if this thread does not already have one
   Prefer `scripts/agent-start-task-worktree.ps1` for this step.
2. inspect current repo truth
3. create or update a dated plan in `plans/YYYY-MM-DD-<slug>.md`
   Any plan that claims OpenCode CLI/TUI parity must include a short parity-intake section before implementation, naming the upstream route/event/source of truth, the normalized OpenCodeAvalonia contract, the capability/toggle gate, the app/TUI code that must not be copied, and the tests that prove delegation rather than porting.
4. list assumptions and unknowns
5. record a flat done ledger or checklist for the requested scope, including docs, validation, and handoff requirements
   Also add the `Manual Blocker And Bypass Ledger` from `docs/decisions/2026-04-28-manual-blocker-and-bypass-ledger.md` and keep it current through every status report.
   If manual QA is proposed as validation evidence, add an explicit checkpoint following `docs/decisions/2026-04-28-manual-qa-acceptance-checkpoints.md` before treating that proof as accepted.
6. implement or investigate
7. update durable docs in the same turn
8. validate and commit completed work to the task branch without pushing that task branch; the local task-branch commit is part of completing the write task
9. run the Completion Integrity Gate before final reporting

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
Sub-agent prompts are procedural scaffolding, not new product authority.

Every real dispatch should:

1. tell the assignee to read `AGENTS.md` in full first and reread it in full after every compact, compaction, resume, or context loss
2. point the assignee to the current repo authority docs for that area
3. tell the assignee to derive implementation and validation details from current repo state
4. for read-only investigation or review work, forbid mutation and do not require a task worktree, plan file, docs update, ledger update, or commit unless the user explicitly asks for implementation
5. for write work, require the thread's exclusive task worktree, creating one under `C:\Users\operator\source\repos\worktrees` from fetched `origin/dev` only if the thread does not already have one, prohibit edits in the protected root checkout, other workspaces, or directly on `main`/`dev`, and forbid all out-of-repo file mutations even when requested by the user
6. assign one owned work unit with a clear boundary
7. require end-to-end completion inside that boundary, including docs, validation, and a task-branch commit for write work
8. require an explicit done ledger or acceptance check for that owned unit
9. require the `Manual Blocker And Bypass Ledger` for nontrivial write work, including an explicit `clear` statement or concrete open items in status/final reporting
10. leave blockers, incomplete work, bypass/fallback use, and residual risk explicit if the unit cannot close fully
11. require a clear `Blocked` report plus a prompt for a separate outside-repo agent or operator when the requested work requires mutation outside this repo's allowed boundary
12. forbid `No problems`, `complete`, `done`, or equivalent clean wording unless every requested item is implemented, validated, documented, safely handed off, explicitly out of scope, and has no unresolved manual blocker/bypass ledger row

Prompts should point to durable files rather than copying detailed plans, findings, acceptance criteria, or product decisions into the prompt body. The referenced files are the authority; the prompt is only the routing slip.

See `docs/playbooks/agent-dispatch-prompt-standard.md`.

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
- Multiple compatible built-in controls in one host process should eventually share one validated custom sidecar automatically through `OpenCodeAvalonia.Runtime`; each control still presents one active session and hosts still own tabs, panes, and navigation.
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
Once code exists, the standard validation path should be:

```text
dotnet build OpenCodeAvalonia.sln
dotnet test OpenCodeAvalonia.sln
```

Add stronger targeted validation when it becomes available, especially for:

- core contract invariants
- control state transitions
- streaming and cancellation behavior
- approval and tool-mediation behavior
- sample host smoke flow

If validation is blocked, document the exact blocker honestly in the final response and relevant docs.

For normal iteration, use the gated test-selection workflow in `docs/playbooks/test-selection.md`: run `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` for the fast suite, run only the exact slow test or `Risk=<area>` slow-test group that matches the changed code, and rerun every test that failed at any point in the session by exact test name after fixing it. Do not make `Speed!=Slow` the only validation when touched code can affect a tagged slow risk group. Set tool timeouts with the playbook's measured timeout guidance; do not cut off slow tests near expected completion just because the default command timeout is smaller than the slow-suite runtime.

## Update Guidance
- Update `docs/architecture/current-state.md` when live repo truth changes.
- Update `docs/architecture/product-boundary.md` when product-vs-sample boundaries change.
- Update `docs/reference/control-contract.md` when public control inputs, outputs, or lifecycle rules change.
- Update `docs/architecture/repo-map.md` when paths or project layout change.
- Add a decision note under `docs/decisions/` when a change should become durable repo policy.
