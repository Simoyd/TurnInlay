# Plans Index

Plans are dated execution records. They are not automatically current authority after later work lands.

## Current Routing
| Area | Current file |
| --- | --- |
| Post-route gap ledger | `plans/2026-04-28-post-route-boundary-gap-check-plan.md` |
| Overflow compaction raw-rendering fix | `plans/2026-04-28-compaction-overflow-raw-rendering-plan.md` |
| Minimal live compaction original-prompt trigger | `plans/2026-04-30-minimal-compaction-trigger-plan.md` |
| Compaction archive projection restoration | `plans/2026-04-30-compaction-archive-restore-plan.md` |
| Compaction replay/summary projection correction | `plans/2026-04-30-compaction-replay-summary-projection-plan.md` |
| Multiple compaction archive projection correction | `plans/2026-04-30-multiple-compaction-archives-plan.md` |
| Compaction archive nested summary/replay prompt correction | `plans/2026-05-01-compaction-archive-nested-summary-prompt-plan.md` |
| Compaction archive carry-forward correction | `plans/2026-05-01-compaction-archive-carry-forward-correction-plan.md` |
| Compaction convergence fixes | `plans/2026-05-01-compaction-convergence-fixes-plan.md` |
| Current transcript and compaction projection reference | `docs/reference/transcript-projection.md` |
| Shared app/process sidecar topology | `docs/decisions/2026-05-03-shared-app-process-sidecar-topology.md` and `plans/2026-05-03-shared-sidecar-topology-lock-plan.md` |
| Desktop parity seam posture and first-release scope | `docs/reference/desktop-parity-seams.md`, `docs/decisions/2026-05-03-desktop-parity-seam-decisions.md`, `plans/2026-05-03-desktop-parity-seams-capture-plan.md`, and `plans/2026-05-03-first-release-desktop-parity-scope-plan.md` |
| First-release parity implementation sequence | `plans/2026-05-03-first-release-parity-implementation-plan.md`, final WU1-5 gap closure in `plans/2026-05-03-wu1-5-final-gap-closure-plan.md`, and residual final gap-check closure in `plans/2026-05-03-wu1-5-residual-gap-closure-plan.md` |
| Runtime session-runner foundation, cross-workspace/WU6 isolation, and sidecar startup security | `plans/2026-05-04-runtime-session-runner-foundation-plan.md` |
| RC prioritization after WU1-5 | `plans/2026-05-03-rc-prioritization-plan.md` |
| RC broad research synthesis after WU1-5 | `plans/2026-05-03-rc-broad-research-synthesis-plan.md` |
| Transcript copy side-action bottom alignment | `plans/2026-05-01-transcript-copy-bottom-align-plan.md` |
| Original prompt/final output after compaction correction | `plans/2026-04-29-hide-pre-compaction-prompt-plan.md`, `plans/2026-04-29-compaction-prompt-output-fix-plan.md`, and `plans/2026-04-28-original-prompt-after-compaction-plan.md` |
| Virtualized compaction recall UI implementation | `plans/2026-04-28-virtualized-compaction-recall-plan.md` |
| Virtualized compaction recall gap analysis | `plans/2026-04-28-virtualized-compaction-recall-gap-analysis-plan.md` |
| Route-first `/turns` implementation record | `plans/2026-04-28-route-first-turn-boundary-seam-plan.md` |
| Code-reduction options, with `/turns` now treated as landed for current-RID dev | `plans/2026-04-27-code-reduction-deknot-options-plan.md` |
| Locked incomplete non-reduction work, with later supersession notes applied | `plans/2026-04-27-locked-in-incomplete-work-plan.md` |
| Repo-wide docs optimization | `plans/2026-04-28-repo-wide-docs-optimization-plan.md` |
| Agent documentation optimization RC | `plans/2026-05-08-agent-docs-optimization-rc-plan.md` and active implementation record `plans/2026-05-08-agent-docs-optimization-implementation-plan.md` |
| Manual blocker/bypass workflow | `plans/2026-04-28-manual-blocker-and-parallel-workflow-plan.md` |
| Manual QA acceptance checkpoints | `docs/decisions/2026-04-28-manual-qa-acceptance-checkpoints.md` |
| Agent workflow scripts | `plans/2026-04-28-agent-workflow-tooling-plan.md`, `plans/2026-04-30-fast-merge-closeout-plan.md`, `plans/2026-04-30-fastpath-cleanup-hardening-plan.md`, `plans/2026-04-30-fastpath-root-launch-plan.md`, plus `docs/playbooks/agent-workflow-scripts.md` |
| Philosophy and workflow hardening | `plans/2026-05-01-philosophy-workflow-hardening-plan.md` and `docs/decisions/2026-05-01-philosophy-and-agent-workflow-hardening.md` |
| Future-consideration promotion gate | `docs/decisions/2026-05-02-future-consideration-promotion-gate.md`, `docs/playbooks/future-consideration-promotion-gate.md`, and `plans/2026-05-01-cleanup-readiness-lockdown-plan.md` |
| DebugHost project rename | `plans/2026-05-03-debug-host-rename-plan.md` |
| DebugHost usability/layout pass | `plans/2026-05-03-debug-host-usability-pass-plan.md` |
| Zellij sample percent layout sizing fix | `plans/2026-05-07-zellij-percent-layout-fix-plan.md` |
| Zellij hold-to-close pointer capture fix | `plans/2026-05-08-zellij-hold-close-pointer-capture-plan.md` |
| Temporary GitHub CI disablement | `plans/2026-05-01-disable-ci-plan.md` |
| Cleanup/readiness lockdown program | `plans/2026-05-01-cleanup-readiness-lockdown-plan.md` (closed local implementation record) |
| Sidecar gitlink guard/fix | `plans/2026-04-28-sidecar-gitlink-guard-test-plan.md` |
| Windows worktree/submodule cleanup policy | `plans/2026-04-28-windows-submodule-worktree-cleanup-policy-plan.md` |
| Accessibility validation posture | `docs/decisions/2026-04-28-accessibility-post-rc-validation-policy.md` |
| Transcript no-selector host migration | `plans/2026-04-28-transcript-itemsrepeater-host-plan.md` |

## Current First-RC Posture
- First RC is single/current-RID only for sidecar support.
- Multi-RID sidecar publication, release cache/download identity, and checksum/signature policy are future release work.
- Existing RID-aware resolver/provenance seams remain, but agents should not implement or validate other RIDs unless a later task explicitly changes the RC scope.

## Historical Records
Older files under `plans/` preserve execution evidence. When they conflict with `AGENTS.md`, `docs/architecture/current-state.md`, a current decision record, or this index, treat them as historical unless they contain a later explicit supersession note.

## Route By Area

| Area | Current route | Historical caution |
| --- | --- | --- |
| Current gap ledger | `plans/2026-04-28-post-route-boundary-gap-check-plan.md` | `plans/2026-04-28-implementation-gap-check-plan.md` is pre-route and stale for `/turns` status. |
| `/turns` route seam | `plans/2026-04-28-route-first-turn-boundary-seam-plan.md` | Pre-route deknot plans may still say no authoritative turn-boundary route exists. |
| Remaining code reduction | `plans/2026-04-27-code-reduction-deknot-options-plan.md` plus the post-route gap ledger | Treat `/turns` as landed for the current-RID dev slice, and do not route work toward session-scoped event cursor replay as a retained repo obligation. |
| Visible context sample path | `plans/2026-04-27-visible-context-history-remediation-plan.md` for semantics, plus current sidecar decisions for runtime proof | Official-sidecar validation text in the plan body is historical only. |
| Provider-only staged context | `docs/reference/control-contract.md` and the post-route gap ledger | Staged-context plans are advanced/custom-artifact history, not the sample/debug context button path. |
| Compaction collapse | `docs/reference/transcript-projection.md`, `docs/reference/control-contract.md`, and `plans/2026-04-28-post-route-boundary-gap-check-plan.md` | Fake fixture, prompt-first, and pre-`/turns` plans are historical; use the transcript projection reference before dated compaction plans. |
| Live compaction summary UI | `docs/reference/transcript-projection.md` plus `plans/2026-05-01-compaction-convergence-fixes-plan.md`, `plans/2026-05-01-compaction-archive-carry-forward-correction-plan.md`, and `plans/2026-05-01-compaction-archive-nested-summary-prompt-plan.md` for execution history | `plans/2026-04-30-compaction-normal-message-plan.md` and earlier minimal-trigger/self-nesting wording are superseded for projection shape. Current behavior is summarized in `docs/reference/transcript-projection.md`. |
| Virtualized compaction recall UI | `plans/2026-04-28-virtualized-compaction-recall-plan.md` plus `plans/2026-04-28-virtualized-compaction-recall-gap-analysis-plan.md` | Local compacted detail is primary; runtime recall is a row-local secondary source only when safe local archive detail is absent, and neither normal UI nor direct public recall appends recalled messages to the transcript, but row-local runtime-recall tests, snapshot import/reprojection proof, and slow-risk validation remain incomplete. |
| Overflow compaction rendering | `plans/2026-04-28-compaction-overflow-raw-rendering-plan.md` plus the post-route gap ledger | Raw overflow rendering is closed for complete route facts; snapshot reprojection remains separate. |
| Sidecar policy | `docs/decisions/2026-04-27-custom-sidecar-only-runtime-policy.md`, `docs/decisions/2026-05-03-repo-sidecar-version-lock-policy.md`, and `docs/decisions/2026-04-28-first-rc-current-rid-sidecar-scope.md` | Any official-sidecar, old cache, ambient `PATH`, arbitrary custom suffix, dynamic sidecar-version negotiation, or multi-RID first-RC claim is stale. |
| Shared sidecar topology | `docs/decisions/2026-05-03-shared-app-process-sidecar-topology.md`, `docs/decisions/2026-05-04-sidecar-startup-connection-security.md`, `plans/2026-05-03-shared-sidecar-topology-lock-plan.md`, `plans/2026-05-03-first-release-parity-implementation-plan.md`, `plans/2026-05-03-rc-prioritization-plan.md`, and `plans/2026-05-04-runtime-session-runner-foundation-plan.md` | Same-workspace and cross-workspace built-in leasing, failed-startup lease cleanup, manager-owned `/global/event`, per-workspace bootstrap facts, route-backed catalog/navigation filtering, focused approval/question/cancellation request scoping, loopback-only launch validation, generated internal Basic auth, OpenCodeAvalonia-owned surface redaction/no-public-leak guardrails, and fail-closed unauthorized behavior are implemented; inherited environment visibility inside upstream-owned sidecar shell/tool/plugin execution remains Desktop-equivalent runtime behavior, and broader shared-topology proof still requires later tool/action, snapshot, provider/account, composer, and Windows/current-RID validation work. |
| Desktop parity seams | `docs/reference/desktop-parity-seams.md`, `docs/decisions/2026-05-03-desktop-parity-seam-decisions.md`, `plans/2026-05-03-desktop-parity-seams-capture-plan.md`, and `plans/2026-05-03-first-release-desktop-parity-scope-plan.md` | Keep parity at HTTP/SSE runtime routes and shared sidecar topology; first-release scope is the reusable operator control/runtime foundation, and non-first-release items are split into locked-out product/control features, host-owned responsibilities, and deferred OpenCodeAvalonia work. |
| First-release parity implementation | `plans/2026-05-03-first-release-parity-implementation-plan.md`, `plans/2026-05-03-wu1-5-final-gap-closure-plan.md`, `plans/2026-05-03-wu1-5-residual-gap-closure-plan.md`, `plans/2026-05-04-runtime-session-runner-foundation-plan.md`, and `plans/2026-05-07-provider-boundary-samplehost-evidence-plan.md` | Work Units 1-5 are landed through sidecar truth, shared leasing, `/global/event` fanout, coherent bootstrap/capability state, route-backed session lifecycle/catalog/navigation facts, no-active catalog invalidation after successful list/get/direct-child catalog proof, explicit child-route fail-closed behavior, and stale imported model scrubbing; the runtime session-runner foundation, cross-workspace/WU6 isolation slice, and sidecar startup/connection security are also landed. Remaining units cover tool/action visibility, broader snapshot truth, provider/account boundary audit, composer reproof, then Windows/current-RID live validation; provider credentials stay OpenCode/provider-owned unless a later promoted pass-through seam proves a concrete need. |
| RC prioritization | `plans/2026-05-03-rc-prioritization-plan.md`, completed broad research synthesis in `plans/2026-05-03-rc-broad-research-synthesis-plan.md`, implementation handoff in `plans/2026-05-04-runtime-session-runner-foundation-plan.md`, scroll/SampleHost proof in `plans/2026-05-05-scroll-samplehost-proof-plan.md`, manual evidence/boundary clarification in `plans/2026-05-07-provider-boundary-samplehost-evidence-plan.md`, and dynamic pane Stage A in `plans/2026-05-07-zellij-dynamic-pane-stage-a-plan.md` | The broad research synthesis is complete, and the runtime session-runner foundation, cross-workspace/WU6 isolation, sidecar startup/connection security, layout-aware transcript bottom-follow proof, early no-workaround Zellij-parity SampleHost shell proof, and sample-owned dynamic pane add/close layout-testing slice are landed. The user-accepted 2026-05-07 screenshots close scoped SampleHost tab-level two-workspace live-pane smoke for `chat`/`chat2` only. The broader RC sequence now returns to post-SampleHost WU7/WU10 operator parity, WU9 provider/account boundary audit, WU8 snapshot/recovery truth, split smoke/sample reproof, final polish, WU11 validation, and RC packaging/evidence without assuming the early sample host proves later archive/retention/parity work. |
| Advanced samples and implementer playbooks | `plans/2026-05-07-provider-boundary-samplehost-evidence-plan.md`, `docs/architecture/product-boundary.md`, and `docs/reference/desktop-parity-seams.md` | Advanced samples/playbooks are the sustainability model for niche ADE-builder extension patterns. Product-supported wrappers stay limited to the reusable operator/runtime foundation; host-shell/settings examples remain illustrative; obscure OpenCode route families are downstream-owned unless explicitly promoted into typed runtime contracts. Do not create `SampleOrchestration`, expose managed sidecar internals, or imply a one-to-one wrapper commitment for every OpenCode API. |
| Scroll and early Zellij sample proof | `plans/2026-05-05-scroll-samplehost-proof-plan.md` and `plans/2026-05-07-provider-boundary-samplehost-evidence-plan.md` | Implements the layout-aware transcript bottom-follow fix/proof and the early `samples/OpenCodeAvalonia.ZellijSampleHost` shell proof with tests under `tests/OpenCodeAvalonia.ZellijSampleHost.Tests`; the SampleHost follow-up adds the top-level `run.bat`/`debug.bat` split, Debug current-RID dev-sidecar ensure/copy behavior, test-sidecar opt-out, close-time started/pending pane shutdown, and pending-operation button re-render proof. User-accepted manual screenshots additionally validate scoped tab-level workspace selection, effective path display, explicit Start, live responses, and distinct observed conversation state for Workspace A `chat` and Workspace B `chat2`; later WU7/WU8/WU9/WU10/WU11 parity, recovery, provider/account, pane off/archive, and live-validation claims remain deferred to their owning plan units. |
| Worktree cleanup with submodules | `docs/decisions/2026-04-28-windows-submodule-worktree-cleanup.md` | Cleanup must target the completed task worktree, not the protected root checkout; Windows long-path deletion is only for already-merged task worktrees after safety checks. |
| Script-backed agent workflow operations | `docs/playbooks/agent-workflow-scripts.md`, `docs/decisions/2026-04-28-agent-workflow-scripts.md`, `plans/2026-04-30-fast-merge-closeout-plan.md`, `plans/2026-04-30-fastpath-cleanup-hardening-plan.md`, and `plans/2026-04-30-fastpath-root-launch-plan.md` | Scripts are guardrails around the existing policy; blocked output is not permission to bypass the workflow manually, fast-path closeout is only for already-integrated branches with explicit prior-validation evidence, and cleanup recovery is limited to proven completed task worktrees. |
| Agent documentation optimization | `plans/2026-05-08-agent-docs-optimization-rc-plan.md` and implementation record `plans/2026-05-08-agent-docs-optimization-implementation-plan.md`, with prior agent-docs pass in `plans/2026-05-01-agent-docs-optimization-plan.md` and repo-wide docs pass in `plans/2026-04-28-repo-wide-docs-optimization-plan.md` | The 2026-05-08 RC captured six read-only xhigh lanes for commands, testing, project structure, code style, git workflow, and boundaries; the implementation record freezes the selected non-semantic routing/clarity baseline and applies docs updates without weakening `AGENTS.md` workflow policy. |
| Sidecar gitlink guard | `plans/2026-04-28-sidecar-gitlink-guard-test-plan.md` | The current failure is resolver-pin drift after a submodule gitlink advance, not a cache/root-checkout problem. |
| Debug host and Zellij sample host split | `docs/decisions/2026-05-02-debug-host-and-zellij-sample-host-split.md`, `docs/architecture/product-boundary.md`, `docs/architecture/current-state.md`, `plans/2026-05-03-debug-host-rename-plan.md`, and `plans/2026-05-03-debug-host-usability-pass-plan.md` | The one-control debug/proof implementation is now `OpenCodeAvalonia.DebugHost`; Zellij parity is promoted to pre-RC richer sample-host work, not reusable-control or DebugHost scope. |
| Sample orchestration | `docs/decisions/2026-05-02-sample-orchestration-rejected.md`, `docs/decisions/2026-05-02-sample-common-code-product-boundary.md`, `docs/architecture/product-boundary.md`, and `docs/architecture/repo-map.md` | Rejected: do not create `samples/OpenCodeAvalonia.SampleOrchestration`, its tests, or an equivalent sample orchestration layer. |
| Zellij sample layout | `docs/decisions/2026-04-23-sample-host-zellij-swap-layout-subset.md`, the debug/sample split decision, `plans/2026-05-03-rc-prioritization-plan.md`, percent sizing fix `plans/2026-05-07-zellij-percent-layout-fix-plan.md`, dynamic pane Stage A `plans/2026-05-07-zellij-dynamic-pane-stage-a-plan.md`, and hold-to-close pointer capture follow-up `plans/2026-05-08-zellij-hold-close-pointer-capture-plan.md` | Promoted to pre-RC richer sample-host scope; implement as host-owned sample-shell layout behavior, not product-control scope. Stage A supports sample-owned pane add/hold-to-close removal for layout testing; archive/reopen and destructive retention are future staged work only. |
| Public API classification | `docs/reference/control-contract.md` and `docs/reference/compatibility-versioning.md` | Retained host-provided session/direct-runtime seams are `EditorBrowsable(Advanced)` escape hatches; normal black-box control/runtime APIs remain visible. |
| Current post-route engineering | `plans/2026-04-28-post-route-boundary-gap-check-plan.md` | CI/release, non-Windows, speech, and stable API work are hard-descoped; provider-overflow is later user/manual live compaction proof and formal accessibility validation is post-RC; richer sample-host/Zellij routing is superseded by the RC prioritization plan as pre-RC sample/starter work. |
| Future, deferred, or speculative items | `docs/playbooks/future-consideration-promotion-gate.md` | Do not promote future-looking, research-only, external/upstream-owned, historical, or transient conversational items into current gaps, roadmap obligations, validation requirements, public API promises, plan routing, or completion criteria without explicit user promotion. |
| Future release readiness | `docs/reference/release-readiness.md` | Stronger release claims still need recorded CI, pack, sidecar, slow-risk, and manual evidence, but that is future-plan scope. |

High-risk historical areas that need visible caution before reuse:

- visible-context, context-byte, and staged-context interpretation plans from 2026-04-26 and 2026-04-27
- pre-route deknot/gap plans that said no authoritative turn-boundary route existed
- event cursor replay wording in older route-first/deknot plans; current behavior is best-effort session-filtered SSE plus local filtering, refresh/reconciliation, unfiltered fallback, and polling fallback, not a retained replay-protocol roadmap
- fake compaction/context fixture plans that predate route-backed `/turns` facts
- official-sidecar or old runtime-cache validation matrices from before custom-sidecar-only policy

## Adding Plans
- Create a dated plan for nontrivial write or durable handoff work. Read-only investigations report recommended edits without creating plans unless the user asks for implementation or a durable handoff artifact.
- Include a flat done ledger.
- Include a `Manual Blocker And Bypass Ledger` from `docs/decisions/2026-04-28-manual-blocker-and-bypass-ledger.md`, even when clear.
- If user manual QA is used as validation evidence, ask and record the explicit checkpoint from `docs/decisions/2026-04-28-manual-qa-acceptance-checkpoints.md`.
- Record validation and blockers honestly.
- Record unavailable manual resources, product decisions, external mutation blockers, and any bypass/fallback used or proposed.
- Add a supersession note later if the plan becomes stale enough to mislead future agents.
- Update this index when a new plan becomes current routing authority or when an older plan is hazardous enough to need explicit caution.
- Prefer a short current-reference route over copying long behavioral paragraphs into this index.
- Classify material future/deferred/speculative items with `docs/playbooks/future-consideration-promotion-gate.md`; ask before promoting them into current scope, and record explicit user promotion decisions durably during write work.
