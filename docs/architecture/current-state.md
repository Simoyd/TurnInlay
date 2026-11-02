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

Selected custom source: `ef16cb7f6df369e0ecfc3ac076f0b17502286379`, stamped `2.2.5-avalonia.dev`, on parent branch `ai/sidecar-225`. The D6 candidate connects the owned provider-setup bootstrap and both source pins/gitlink before artifact construction. Official 2.2.5 is `9bbb8ce18c80f099e0e448775f59d965ead40a21`; the real ordered baseline merge and additive custom lineage are retained.

- Native `/api/session` uses preallocated durable inbox IDs with steer/queue delivery, ID-specific cancellation and native interrupt. Lazy startup and `/new` retain the initialized shared transport without creating an empty conversation; `/new` does not delete the old native session or its rules.
- One manager-owned `/api/event` stream per compatible built-in process feeds isolated session consumers. Located events require matching location and session; process-native locationless execution facts require an exact attached/related-child session, never a workspace wildcard. Subscribe-before-baseline uses existing native sequence/watermark facts, not replay. Advanced external transient recovery reconnects on the same route after one second and reloads an authoritative baseline with writes closed; built-in/managed terminal failures remain fail-closed.
- Native providers/models/defaults/agents/commands, permissions, Forms, actions, file mentions and todo/tool metadata map to normalized contracts. Provider overlays/secrets are not public catalog data. Sharing is unavailable and rejects before HTTP.
- Generic experimental transcript read models derive current rows, completed compact descriptors and one selected body from canonical native messages and existing sequence numbers. There is no extra body table/store. Preview is normalized to 80 UTF-16 units, shortened as 77 plus `...`. One presentation owner/expanded region, full selected bodies, separate predecessor summary and stale-work retirement remain.
- The latest full completed summary starts the current seam with exact identity/sequence validation and renders once top-level even while its region is selected. Retry stages revert without eager deletion; native prepared admission owns commit. Operator Always rules carry native `experimental.inherit=false`: they survive same-session reattach but do not flow into children or forks; intentional host/native policy still inherits.
- Native assistant `experimental.retryHistory` persists attempt/budget/schedule/start/disposition facts. Producer policy is ten general retries with a separate three-timeout allowance. Runtime/Controls normalize and display facts; they do not invent a budget or successful Final. Historical rows are copy-only; Retry belongs only to the eligible latest failed/interrupted prompt.
- Provider-only staged context is private session-row state, bound by explicit manual prompt admission and consumed at provider-attempt commitment, without automatic restoration after dispatch. Ordinary visible context is persisted history without execution wake. Neither path edits the draft or fabricates compaction facts.
- Typed native Subagent origin plus invocation receipts bind exact parent/message/call/child/prompt. Fresh/resumed/background ownership, request freshness and server-side pending-fact guards govern routing. Always grants and confirmed history belong to the child session; activity caches do not retain duplicate child bodies/results.
- Snapshots are schema-3 body-free exact-session references; host-opt-in autosave uses `native-v2`. Old snapshots/session data are not imported or migrated. Private profile storage uses fresh `data/opencode-v2.db`; old external data stays untouched.
- Generated header-only Basic authentication uses fixed user `opencode` and owned `OPENCODE_PASSWORD`. No `--pure` flag: PureMode selects the existing empty plugin source. SidecarEnsure builds `packages/cli` with `--skip-web-ui`, reads `cli-*` output, and retains `opencode-*` executable/archive names and exact source/RID/hash/provenance validation.

## Current Proof And Limits

D6 source checkpoint: standalone falsifier **failed** with 401, then exact **passed** and repeated **passed** 10/10 after scoping the private-tool scrub. Native private-auth/PureMode **passed** 4/4 including existing auth tests; child/environment/process **passed** 28/28; PTY **passed** 8/8. Root check **passed** 35 typechecks with lint warnings; focused parent checks **passed** 14/14. D6 current-artifact and final suite proof are **not run** at this candidate checkpoint; preceding D3–D5 proof below does not cover D6.

Targeted repair proof: solution build **passed** with zero warnings/errors; canonical fast **passed** 2,175 with four existing Windows-only skips; helper-driven all-slow **passed** 46/46 (25 Runtime + 21 Controls, including 19 native artifact cases). The final archived-user Undo/Redo extension additionally **passed** its exact artifact test. Both samples stage source `7a69742850`, `linux-x64`, SHA-256 `e5c8a8e4e1cf506e7ef023e09875d84e271ed6dccd521908153b1fbf8028e7a6`. Core create/prompt **passed** 99/99; generation and root check **passed** (35 typecheck tasks, lint warnings retained). This closes executable proof for the three native-session findings, not primary acceptance or the separate setup finding.

Primary-run proof on the preceding product candidate `eddce376a7ca06d04ade4f764106c67de15e0352` / upstream `4135e9875c`: solution build **passed** (zero warnings/errors); canonical fast **passed** 2,166 with four existing Windows-only skips; all-slow **passed** 43/43 (Runtime 22 + Controls 21), including 16 native artifact cases and large-event checks. Both samples staged identical `linux-x64` native executables, SHA-256 `7f1f7904957b2002cb00ed43e1bbdf4f39b04c006c0be788728496a13a253d8d`. These earlier results do not prove the targeted repairs; [their validation record](2026-11-01-sidecar-validation-history.md#targeted-native-session-review-repairs--2026-11-02) tracks current falsifiers and reproof.

On that preceding candidate, upstream `bun run check` **passed** lint/SDK docs and 35/35 typecheck tasks, with warnings. Core create/prompt/migration **passed** 133/133 plus two adjacent identity cases after fixture-ancestry isolation; the original failures and failed ceiling attempt remain recorded. Native retry TestClock policy **passed** 2/2; live representative recovery/cancel/nonretryable persistence/reattach/recall passed, but ten live backoffs/exhaustion were **not run**.

Windows/managed-WSL execution, GUI and manual real-provider quality are **not run**. PowerShell parser/runtime execution is **blocked** by missing native `pwsh`; deterministic source assertions passed. No clock repair, release or exhaustive reliability claim follows. All detailed A–H receipts, construction failures, prior intake results and their later disposition are preserved in [the validation history](2026-11-01-sidecar-validation-history.md#final-integrated-native-proof-reported-by-the-primary), not repeated as current blockers.

## Decisions And Remaining Handoff

- **D1 (used):** authorized native V2 replacement, no V1 engine/hybrid/compatibility path; required product behavior and security/ownership boundaries retained.
- **D2 (used):** authorized fresh V2 storage and schema-3 references, no old-session migration or external-data deletion. User disposition and pre-policy review `review-a52223768175` are recorded in the decision.
- **D3 (used):** native non-inheritable marker on direct/routed Always grants, with child/fork filtering; actual artifact proves owning-session reattach and intentional host-policy inheritance.
- **D4 (used):** remove eager Retry commit; native prepared admission owns deletion. Artifact cancellation after stage, preparation rejection and injected uncertain transport preserve exact canonical originals through Redo without duplicate prompt writes; successful Retry replaces the failed prompt.
- **D5 (used):** newest canonical full summary at the current seam, exact boundary validation and one visible current copy during selection. Live successive compactions with intervening visible input, reattach, selected/older/predecessor/collapse and Undo/Redo are proved; back-to-back canonical summaries are also covered by source/import fixtures.
- **D6 (used):** provider setup owns a Runtime-verified authenticated foreground server and a separately verified CLI with explicit `--server`. Current-RID uses native stdin ownership; managed WSL reuses the fd-3 runner and descriptor verifier. Neither asks native CLI to bootstrap a service or self-spawn a mutable executable. Client connection/control overrides fail closed. Ordinary upstream standalone outside the private tool boundary retains its credential handoff. Artifact reproof remains pending at this source checkpoint.
- **Technical blockers:** D6 executable finishing is in progress. Targeted independent verification remains primary-owned before final handoff. PowerShell and operator-platform limits above remain separate.
- **Human decisions:** none outstanding. **Bypasses:** none. Deferred publication is not a blocker.
- **Remaining primary action:** complete the consolidated review repairs, reprove affected behavior and request targeted verification of the corrected hard-risk mechanisms before final handoff. Initial read-only review lanes `review-885395953e95` (process/artifact/profile) and `review-fc2fd8762f61` (native session/ownership) reviewed frozen parent `104a8301b` / upstream `4135e9875c`; neither ran executable checks. No whole-upgrade acceptance is declared.

## Other Retained Evidence

- The 2026-08-22 sanitized parent publication snapshot and private-history non-merge warning remain in [the retained publication record](2026-11-01-sidecar-validation-history.md#publication-history-state); this does not verify today's remote/operator surfaces or authorize publication.
- Memory/lifecycle and clock incident failures remain in [the retained runtime record](2026-11-01-sidecar-validation-history.md#runtime-and-sidecar-truth) and their dated plans. Native replacement is not proof of the original Windows symptom or clock repair.
- DumpMcp is separate non-product tooling; [its playbook](../playbooks/windows-dump-mcp.md) owns offline-session mechanics and operator proof. It does not authorize generic Windows interop.
