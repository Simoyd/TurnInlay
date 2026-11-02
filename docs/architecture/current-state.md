# Current State

Last updated: 2026-11-02

This is a contributor mechanism dashboard, not public product-readiness evidence. Source presence and passing tests do not establish security, usability, platform support or release fitness. See [alpha status](../reference/alpha-status-and-known-limitations.md).

## Authority And Reading Order

1. `AGENTS.md` owns operating policy, worktree/write boundaries and completion integrity.
2. [Decisions](../decisions/README.md) own locked policy; the [native V2 clean break](../decisions/2026-11-01-native-v2-clean-break.md) owns this upgrade.
3. [Product boundary](product-boundary.md) owns host/control/sample responsibilities.
4. This dashboard owns current engineering state; [control contract](../reference/control-contract.md), [transcript projection](../reference/transcript-projection.md), and [compatibility](../reference/compatibility-versioning.md) own detailed current behavior.
5. [Plans index](../../plans/README.md) routes historical execution evidence. V1 plans are not native implementation policy.

## Product And Workflow

- The product is the reusable `.NET 10` Core/Runtime/Controls foundation under `src/`, centered on one embeddable `OpenCodeControl`, not a finished ADE shell. DebugHost and Zellij SampleHost are proof/starter shells. No `SampleOrchestration` exists or is authorized.
- Hosts own workspace identity, shell/navigation, storage and retention policy, credentials/provider UX, approval policy and surrounding tools. Tool activity visibility does not imply host tool mediation. Native tool IDs normalize into the existing Core presentation; this upgrade does not redesign control chrome/layout.
- Ordinary write work stays in the assigned task worktree. Local `dev_local` and the canonical filesystem upstream authority own guarded local integration; Internet publication, protected-root closeout and cleanup require their separate authority. Local-only upstream commits are valid local candidates, not publication blockers.
- Existing no-Developer-Tools, WSL-native-only, private-data, immutable-launch and host/control ownership boundaries remain unchanged. Detailed operating routes live in [the workflow playbook](../playbooks/agent-workflow-scripts.md), not in this dashboard.
- Zellij remains an early host-owned shell with default exact pane/session shell-state recovery. Archive/reopen, broader recovery/retention, provider UI, final parity and Windows/manual reproof are not newly claimed by the native upgrade.

## Native 2.2.5 Implementation

Selected custom source: `71368b5007bb82b9730e7c642f64cbad337fe7a9`, stamped `2.2.5-avalonia.dev`, on parent branch `ai/sidecar-225`, pinned by local candidate `2643144da`. It adds cross-directory child interaction ownership to the previously accepted `4b7448b822` native upgrade. The session-move repair is accepted for local Linux/current-RID use; Windows/manual proof remains separate. Official 2.2.5 is `9bbb8ce18c80f099e0e448775f59d965ead40a21`; the ordered baseline merge and additive custom lineage are retained.

- Native `/api/session` uses preallocated durable inbox IDs with steer/queue delivery, ID-specific cancellation and native interrupt. Lazy startup and `/new` retain the initialized shared transport without creating an empty conversation; `/new` does not delete the old native session or its rules.
- One manager-owned `/api/event` stream per compatible built-in process feeds isolated exact-session/verified-child consumers across native directory moves; workspace-wide catalogs remain location scoped. Effective canonical placement follows root/worktree/return moves without changing pane identity. `/new` and autosave identity stay anchored to the original resolved root. Subscribe-before-baseline uses native sequence/watermark facts, not replay. Advanced external transient recovery remains same-route; built-in/managed terminal failures remain fail-closed.
- Native providers/models/defaults/agents/commands, permissions, Forms, actions, file mentions and todo/tool metadata map to normalized contracts. Provider overlays/secrets are not public catalog data. Sharing is unavailable and rejects before HTTP.
- Generic experimental transcript read models derive current rows, completed compact descriptors and one selected body from canonical native messages and existing sequence numbers. There is no extra body table/store. Preview is normalized to 80 UTF-16 units, shortened as 77 plus `...`. One presentation owner/expanded region, full selected bodies, separate predecessor summary and stale-work retirement remain.
- The latest full completed summary starts the current seam with exact identity/sequence validation and renders once top-level even while its region is selected. Retry stages revert without eager deletion; native prepared admission owns commit. Operator Always rules carry native `experimental.inherit=false`: they survive same-session reattach but do not flow into children or forks; intentional host/native policy still inherits.
- Native assistant `experimental.retryHistory` persists attempt/budget/schedule/start/disposition facts. Producer policy is ten general retries with a separate three-timeout allowance. Runtime/Controls normalize and display facts; they do not invent a budget or successful Final. Historical rows are copy-only; Retry belongs only to the eligible latest failed/interrupted prompt.
- Successful content-free native idle boundaries no longer project as empty system rows. Their canonical state remains available to lifecycle, pending-input and Retry logic; errors/cancellations remain visible. The existing rail/template/layout is unchanged. [The regression record](2026-11-01-sidecar-validation-history.md#successful-turn-marker-presentation-repair--2026-11-02) includes the screenshot diagnosis, bounded UI precedent and before/after headless proof.
- Live Working collapse is deferred again: the current suffix remains raw until native persisted turn completion covers an eligible Final. Finishing one provider step does not collapse an active turn, and earlier completed intervals remain grouped while a later turn runs. Reattach uses the same native sequence facts. Existing disclosures, selected history and the empty-idle-row repair are unchanged.
- Session/startup/control-action errors now use the existing composer notice-card pattern with selectable, wrapped and automation-labelled text; they no longer depend on a session flyout or sample-only badge. No new glyph, modal, automatic retry, focus movement or global/repository OpenCode configuration change is introduced.
- Provider-only staged context is private session-row state, bound by explicit manual prompt admission and consumed at provider-attempt commitment, without automatic restoration after dispatch. Ordinary visible context is persisted history without execution wake. Neither path edits the draft or fabricates compaction facts.
- Typed native Subagent origin plus invocation receipts bind exact parent/message/call/child/prompt. Fresh/resumed/background ownership, request freshness and server-side pending-fact guards govern routing. Always grants and confirmed history belong to the child session; activity caches do not retain duplicate child bodies/results.
- Snapshots are schema-3 body-free exact-session references; host-opt-in autosave uses `native-v2`. Old snapshots/session data are not imported or migrated. Private profile storage uses fresh `data/opencode-v2.db`; old external data stays untouched.
- Generated header-only Basic authentication uses fixed user `opencode` and owned `OPENCODE_PASSWORD`. No `--pure` flag: PureMode selects the existing empty plugin source. SidecarEnsure builds `packages/cli` with `--skip-web-ui`, reads `cli-*` output, and retains `opencode-*` executable/archive names and exact source/RID/hash/provenance validation.

## Current Proof And Limits

Current session-move proof: solution build **passed** with zero warnings/errors; final canonical fast **passed** 2,230 with four existing Windows-only skips; final helper-driven all-slow **passed** 55/55 (Runtime 34 + Controls 21). The two initial review findings were reproduced and repaired: catalog I/O no longer blocks move reduction, and retired errors cannot populate replacement UI. Corrective focused proof **passed** 19 runtime and 8 control cases. Six normal/narrow fault/no-fault snapshots were generated and visually inspected. Targeted review verification **passed**; all earlier failures and corrections are retained in the history.

Both sample app-local `linux-x64` artifacts use source `71368b5007`, `2.2.5-avalonia.dev`, executable SHA-256 `e9601e6decd252470a75df327f1a588e0f4e975ada036ab709e236a2407a0db2`; source/RID/hash/authority were verified by the selected-sidecar route. This is not a Windows package/deployment claim.

Current upstream root `bun run check` **passed** lint/SDK docs and 35/35 typecheck tasks, with warnings. Earlier native API/parser/connection/standalone, private-auth/PureMode, tool/process, PTY and retry proofs remain in the history; they are not newly executed checks for this repair. Ten live retry backoffs/exhaustion remain **not run**.

Earlier upgrade reviews D3–D6 remain recorded in the history. This repair's initial changed-boundary review `review-7c950eef707e` found two finishing races; their regressions and cumulative reproof pass. Targeted verification `review-f3d9164d2e46` is clean at source tree `c89714855a99629c78d6a06c2f9a43e952594a54`, with only acceptance-record documentation changed afterward. Source review is separate from executable proof.

Windows/managed-WSL execution, GUI/TUI and manual real-provider login/quality are **not run**. PowerShell parser/runtime execution is **blocked** by missing native `pwsh`; deterministic source/constructed-start-info checks passed. This is local Linux/current-RID acceptance, not Windows deployment, clock repair, release or exhaustive reliability. Detailed A–H receipts, all failed attempts and their dispositions remain in [the validation history](2026-11-01-sidecar-validation-history.md#final-primary-local-acceptance--2026-11-02).

## Decisions And Remaining Handoff

- **D1 (used):** authorized native V2 replacement, no V1 engine/hybrid/compatibility path; required product behavior and security/ownership boundaries retained.
- **D2 (used):** authorized fresh V2 storage and schema-3 references, no old-session migration or external-data deletion. User disposition and pre-policy review `review-a52223768175` are recorded in the decision.
- **D3 (used):** native non-inheritable marker on direct/routed Always grants, with child/fork filtering; actual artifact proves owning-session reattach and intentional host-policy inheritance.
- **D4 (used):** remove eager Retry commit; native prepared admission owns deletion. Artifact cancellation after stage, preparation rejection and injected uncertain transport preserve exact canonical originals through Redo without duplicate prompt writes; successful Retry replaces the failed prompt.
- **D5 (used):** newest canonical full summary at the current seam, exact boundary validation and one visible current copy during selection. Live successive compactions with intervening visible input, reattach, selected/older/predecessor/collapse and Undo/Redo are proved; back-to-back canonical summaries are also covered by source/import fixtures.
- **D6 (used):** provider setup owns a Runtime-verified authenticated foreground server and a separately verified CLI with explicit `--server`. Current-RID uses native stdin ownership; Windows' existing contained stdin lease accepts the caller's redirection request without changing suspended image verification/Job containment; managed WSL reuses the fd-3 runner and descriptor verifier. No native service/self-spawn. Private native parser configuration removes wizard generation, and the parsed API handler rejects custom headers, changed URL authority/userinfo and redirects before the credentialed API fetch. Parent checks reject actual wizard/header-alias spellings as well as connection/control overrides. Ordinary nonprivate upstream behavior remains. Current-RID artifact proof passed; Windows/managed-WSL source proof does not substitute for the operator checkpoint.
- The session-move repair's compact adopted M1–M3 decisions, incident evidence, UI precedent and current proof are in [its record](2026-11-01-sidecar-validation-history.md#session-directory-moves-and-visible-faults--2026-11-02).
- **Technical blockers:** none for the accepted local repair; no review finding remains unresolved. PowerShell and operator-platform proof limits remain separate.
- **Human decisions:** none outstanding. **Bypasses:** none. Deferred publication is not a blocker.
- **Handoff:** the task commit containing this entry preserves the finished session-move repair, tests, documentation and local evidence. Next is operator-owned Windows-native/manual validation or separately authorized local closeout. Protected-root integration, filesystem-upstream closeout, Internet publication and worktree cleanup were not requested. Global/repository OpenCode configuration, agent policies and worktree skills are unchanged.

## Other Retained Evidence

- The 2026-08-22 sanitized parent publication snapshot and private-history non-merge warning remain in [the retained publication record](2026-11-01-sidecar-validation-history.md#publication-history-state); this does not verify today's remote/operator surfaces or authorize publication.
- Memory/lifecycle and clock incident failures remain in [the retained runtime record](2026-11-01-sidecar-validation-history.md#runtime-and-sidecar-truth) and their dated plans. Native replacement is not proof of the original Windows symptom or clock repair.
- DumpMcp is separate non-product tooling; [its playbook](../playbooks/windows-dump-mcp.md) owns offline-session mechanics and operator proof. It does not authorize generic Windows interop.
