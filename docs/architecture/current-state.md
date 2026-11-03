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

Selected custom source: `207e1398d4bd5bb570693dafff4e2542274b354b`, stamped `2.2.5-avalonia.dev`, on parent branch `ai/sidecar-225`, pinned by `8499ec79d`. It adds opt-in native API scopes and the reviewed explicit-default-port producer/validator correction to the previously accepted `71368b5007` session-move repair. Local nonprivileged-port proof and targeted source review are complete; platform/privileged-port limits remain below. Official 2.2.5 is `9bbb8ce18c80f099e0e448775f59d965ead40a21`; the ordered baseline merge and additive custom lineage are retained.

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
- Explicit native API access is default-off. A verified helper borrows an enabled exact-identity owner or temporarily owns an unoccupied profile, exposing native HTTP/SSE/plugin RPC through a redirected-stdio connection scope. SQLite lifetime locking precedes native application boot; busy profiles never create a second database owner or poison unrelated startup. There is no global daemon, AuthSwitcher callback, auth policy or polling broker.

## Current Proof And Limits

Native API attachment focused artifact/setup proof **passed** 45/45; final canonical fast **passed** 2,239 with four existing Windows-only skips; helper-driven all-slow **passed** 66/66 (Runtime 45 + Controls 21). Solution build **passed** with zero warnings/errors and stages both Linux sample artifacts. Early EOF/broken-output defects and fixture/legacy-assertion failures were repaired and their exact regressions passed. [The retained record](2026-11-01-sidecar-validation-history.md#opt-in-native-api-attachment--2026-11-02) records every attempt and disposition.

Both sample `linux-x64` executables use final source `207e1398d4`, `2.2.5-avalonia.dev`, SHA-256 `89dd59fd6eca850cc65a620d4553647a5230d389fb691ed675e20e4f7538e42f`. Solution build, canonical fast 2,239 (four existing Windows-only skips), all-slow 66/66 and upstream root `bun run check` (35/35 typecheck tasks, 34 cache hits, warnings) were rerun and **passed** on this final source. This is selected-artifact Linux proof, not deployment or a Windows artifact claim.

Independent native API security/lifecycle review `review-69e1ede81bd8` found one explicit HTTP port-80 normalization regression and no other material finding in its scope. The producer/validator correction passes 140/140 native URL cases over ten runs and final selected-artifact cumulative reproof; targeted source verification `review-a6ae61bf9ab9` is clean. Live port-80 validation is **blocked** by this Linux host's privileged-port permission (`EACCES`); no privileges or machine configuration were changed. [Native API access](../reference/native-api-access.md) owns the interface; [the decision](../decisions/2026-11-02-opt-in-native-api-attachment.md) owns N1–N3 and the bounded acceptance.

Windows/managed-WSL execution, GUI/TUI and real-provider/real-account validation are **not run**. AuthSwitcher, external/global configuration and real credentials remain untouched. PowerShell execution remains **blocked** by missing native `pwsh`; no PowerShell script changed here. Ten live retry backoffs/exhaustion, clock repair and release/platform readiness remain unclaimed.

## Decisions And Remaining Handoff

- Native API N1–N3 are recorded once in [the owning decision](../decisions/2026-11-02-opt-in-native-api-attachment.md). Earlier native-upgrade D1–D6 and session-move M1–M3 remain in their retained records; intentional connection grants supersede only the blanket non-exposure/unconditional-helper-start assumptions, not immutable launch or private CLI authority guards.
- **Technical blockers:** none for the tested nonprivileged-port Linux connection paths; no review finding remains unresolved. Live port-80 proof is blocked by host permissions; Windows/managed-WSL execution remains an operator checkpoint.
- **Human decisions:** none outstanding. **Bypasses:** none. Deferred publication is not a blocker.
- **Handoff:** the local task commit containing this entry preserves the finished native API source, tests, documentation and bounded Linux evidence. Operator validation/deployment and later AuthSwitcher integration remain with their owners. Protected-root integration, filesystem-upstream closeout, Internet publication, deployment and worktree cleanup were not requested. AuthSwitcher and external/global OpenCode configuration remain unchanged.

## Other Retained Evidence

- The 2026-08-22 sanitized parent publication snapshot and private-history non-merge warning remain in [the retained publication record](2026-11-01-sidecar-validation-history.md#publication-history-state); this does not verify today's remote/operator surfaces or authorize publication.
- Memory/lifecycle and clock incident failures remain in [the retained runtime record](2026-11-01-sidecar-validation-history.md#runtime-and-sidecar-truth) and their dated plans. Native replacement is not proof of the original Windows symptom or clock repair.
- DumpMcp is separate non-product tooling; [its playbook](../playbooks/windows-dump-mcp.md) owns offline-session mechanics and operator proof. It does not authorize generic Windows interop.
