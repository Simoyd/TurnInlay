# Head Down Implementation Skill

> Historical maintainer procedure, not instructions for this distribution. See [Contributing](../../CONTRIBUTING.md).

Use this prompt style when the user wants an agent to stop orbiting the problem, coordinate parallel expert passes, and drive a large repo-local implementation through planning, code, docs, validation, and handoff.

This is a prompting skill, not new product authority. Repo files remain the source of truth.

The reusable prompt below is a direct-build, end-to-end template. Do not apply its final validation duties as readiness gates to a coordinated source-only assignment; use the source/QA phase boundaries in `AGENTS.md` and the active role instead.

## Style
- Be procedural, direct, and execution-oriented.
- Point agents to durable repo files instead of copying long plan details into chat.
- Split large work into explicit phases only when the work has separable risk surfaces.
- Require the same number and class of subagents in every phase only when the user asks for that level of repeated coverage.
- Keep the coordinating agent responsible for synthesis, implementation decisions, docs, validation, commits, and completion integrity.
- Treat subagent reports as evidence, not completion proof.
- Prefer `Blocked` or `Incomplete` over clean completion wording when any requested scope, docs, validation, or safe handoff remains unresolved.
- Require explicit manual blocker/bypass ledger reporting so missing credentials, unavailable artifacts, manual validation, and fallback paths do not disappear inside layered work.

## Required Repo Guardrails
- Tell the assignee to read `AGENTS.md` in full first and reread it after every compact, compaction, resume, or context loss.
- Tell the assignee that the prompt is procedural only and does not replace repo authority.
- For write work, require `worktree-flow` and the coordinator-assigned exclusive WSL task worktree. Sequential transfer follows quiescence/preflight; parallel workers use temporary isolated allocations. The coordinator consolidates and cleans them during the same prompt, retaining one primary task.
- Forbid edits in the protected root checkout, another workspace, `main`, or `dev`.
- Forbid out-of-repo mutations even if the user authorizes them.
- Require docs updates in the same turn when repo truth changes.
- Require validation according to `docs/playbooks/test-selection.md`.
- Follow the planning/evidence rule in `AGENTS.md`; use a lightweight acceptance checklist and owning docs for actual blocker/proof evidence without requiring build to create or maintain a formal plan.
- Require a local task-branch commit for completed write work unless a safe commit is blocked.
- For upstream work, require the assignee to continue from the local `upstream/opencode` commit through the local parent candidate, complete parent implementation/docs/tests, required sidecar proof, final validation, and local parent handoff. Lack of publication authority, credentials, network access, or reachability is not a local blocker.
- Forbid agent Internet/network remote mutation while allowing guarded exact-filesystem `local` fetch/push. Local closeout to `dev_local` still requires explicit authority and final validation; Internet publication/recovery is operator-owned.
- Require the final response to end with one single-sentence state line naming quality/state and where the work lives.

## Phase Pattern
Use this pattern for broad implementation plans:

1. Current-state rebaseline and slice design.
2. Highest-benefit or highest-risk core implementation.
3. Secondary implementation seams or follow-on work.
4. Local cleanup, API trimming, and docs reconciliation.
5. Locked-in incomplete work closure.
6. Final integration, validation, completion-integrity audit, and handoff.

If the user asks for six `xhigh` agents, say so explicitly in each phase, not only once at the top.

Do not automatically pull release, CI, non-Windows, stable API, or speech work into a phase. Include those lanes only when the current user request or governing authority explicitly makes them scope. For provider-overflow proof, Windows accessibility/manual validation, or sample starter posture, do not silently classify them as hard-descoped; record them as discussion or manual blocker/bypass items if they affect the requested acceptance target.

## Reusable Prompt

```text
You are the direct-build owner for the work governed by:

- <plan-or-doc-1>
- <plan-or-doc-2>
- <additional-authority-files-if-needed>

Before substantive work, read AGENTS.md in full, load `worktree-flow`, then read docs/playbooks/agent-dispatch-prompt-standard.md, docs/playbooks/test-selection.md, the current architecture/reference docs that govern this area, and any designated plan above. After every compact, compaction, resume, or context loss, reread AGENTS.md in full before continuing.

This prompt is procedural only. It does not replace repo authority. Derive exact implementation details, sequencing, acceptance criteria, validation, docs updates, and deferrals from current repo state and the referenced files.

Use the coordinator-assigned exclusive WSL task worktree. Allocate from local dev_local under $HOME/source/repos/worktrees only when no workspace is assigned. Sequential reuse requires explicit terminal/quiescent transfer and preflight; concurrent writers require separate allocations. Normal edits stay in the assigned workspace, never the protected root, main/dev_local or unrelated workspaces. The coordinator's own terminal worker cleanup uses the guarded standing-authority route, not arbitrary external mutation. Internet publication/recovery remains operator-owned.

Use AGENTS.md's planning/evidence rule, a lightweight acceptance checklist, and any already designated plan as scope evidence. Task categories or missing resources do not themselves require a new formal plan or design switch. Respect the active role's plan-writing limits. Record actual blockers, decisions, scoped manual acceptance, and proof limits in owning docs, or an existing plan when the role may maintain it, and summarize them in status/handoff text. Final completion still requires the Completion Integrity Gate against the user request, current authority, actual diff, docs, validation, and local commit.

If the work changes upstream OpenCode, do not stop after making the upstream commit and do not wait for a push. Record the clean local gitlink in parent HEAD, finish all parent code/docs/tests and required current-RID sidecar proof, run final local validation, and commit the parent handoff while retaining the assigned worktree. For OpenCodeAvalonia, generic local-only-gitlink prohibitions guard remote integration only; absent publication authority/credentials/reachability is not a local-phase blocker.

You must use <N> gpt-5.5 xhigh review agents in each phase below only when the user explicitly asks for repeated phase coverage. Choose `scout` for a bounded evidence gap/light review and `investigate` for deep/comprehensive/root-cause/max-confidence or hard-risk review; `xhigh` describes reasoning intent, not role. Do not assign implementation writes to read-only review lanes. For write-capable parallel implementation, use separate agent threads with separate task worktrees and task branches, each with a bounded file scope and its own ledger state. Those branches may be temporarily broken while work is in progress, but each handoff must be committed/validated, incomplete, or blocked. The coordinating agent remains responsible for synthesis, implementation decisions, branch integration, docs, validation, commits, manual blocker/bypass reconciliation, and final completion integrity. Subagent findings are evidence, not completion proof.

Phase 1: Current-State Rebaseline And Slice Design

Use <N> gpt-5.5 xhigh agents in Phase 1.

Agent 1: Audit <core area 1> from current code, tests, docs, and plans.
Agent 2: Audit <core area 2> from current code, tests, docs, and plans.
Agent 3: Audit <core area 3> from current code, tests, docs, and plans.
Agent 4: Audit docs and product-boundary truth for stale or contradictory claims.
Agent 5: Audit public API, compatibility, release, or host-boundary risk only when the authorized task includes that scope; otherwise audit product-boundary risk for the requested engineering work.
Agent 6: Build the validation strategy from docs/playbooks/test-selection.md, including fast tests, affected risk groups, live proof, and timeout needs. Include pack/CI checks only for explicit release/readiness scope and manual checks only when current authority makes them acceptance criteria.

After Phase 1, reconcile the lightweight checklist against current scope and record material decisions/blockers in owning docs. Preserve required source-vs-artifact evidence when relevant. Do not turn this implementation step into a new formal plan or require build to maintain an existing one.

Phase 2: Highest-Benefit Core Implementation

Use <N> gpt-5.5 xhigh agents in Phase 2.

Agent 1: Review or design <highest-benefit implementation seam> before coordinator implementation.
Agent 2: Review adapter/runtime/client support, fallback behavior, and focused-test risk.
Agent 3: Review UI/control/product integration while preserving existing boundaries.
Agent 4: Review persistence, snapshot, negative, or edge-case proof required by the plans.
Agent 5: Review live artifact/runtime proof needs where the support claim requires them.
Agent 6: Review regression risk, docs alignment, validation sufficiency, and overbroad API changes.

After Phase 2, update durable docs and run the strongest honest validation for touched areas. Commit the completed phase to the local task branch if safe.

Phase 3: Secondary Seams Or Follow-On Implementation

Use <N> gpt-5.5 xhigh agents in Phase 3.

Agent 1: Review closure or explicit deferral options for <secondary area 1> based on current proof.
Agent 2: Review closure or explicit deferral options for <secondary area 2> based on current proof.
Agent 3: Review closure or explicit deferral options for <secondary area 3> based on current proof.
Agent 4: Review closure or explicit deferral options for <secondary area 4> based on current proof.
Agent 5: Review closure or explicit deferral options for <secondary area 5> based on current proof.
Agent 6: Review capability gates, unsupported behavior, docs, tests, and fallback deletion safety.

Do not delete fallback or advertise support for any seam unless the required artifact/runtime proof exists. If proof is source-only, fake-server-only, dev-source-only, or capability-gated, record that in the manual blocker/bypass ledger and mark the work incomplete, blocked, or explicitly accepted narrower scope as appropriate.

Phase 4: Cleanup, API, Sample, And Docs Deknot

Use <N> gpt-5.5 xhigh agents in Phase 4.

Agent 1: Review confirmed dead-code candidates and compile-backed evidence.
Agent 2: Review internal extraction candidates only where behavior and public API remain stable.
Agent 3: Review duplicated local boilerplate without creating broad abstractions.
Agent 4: Reassess public API impact where needed for the requested feature; recommend API minimization only when the authorized task explicitly includes API stabilization.
Agent 5: Review sample/reference behavior against the product boundary.
Agent 6: Review product-boundary, public-contract, and validation risk.

Update all affected docs in the same turn and validate focused tests plus relevant risk groups.

Phase 5: Locked-In Incomplete Work Closure

Use <N> gpt-5.5 xhigh agents in Phase 5.

Agent 1: Review closure, block, or deferral state for <incomplete category 1>.
Agent 2: Review closure, block, or deferral state for <incomplete category 2>.
Agent 3: Review release/readiness work only when the authorized task includes it; otherwise verify it remains future-only and not a hidden dependency.
Agent 4: Review docs truth reconciliation.
Agent 5: Review compatibility, host-boundary, or API guidance only when the authorized task includes it; otherwise verify no current item depends on it.
Agent 6: Review accessibility and validation criteria only when the authorized task includes them; otherwise verify the requested work does not claim accessibility/release readiness and record any Windows-only manual proof need as discussion rather than silently descoping it.

If any requested area remains unfinished, manually blocked, or dependent on an unaccepted fallback/bypass, record the remaining work, evidence, and next action in owning docs and the handoff. Task size alone is not a design gate; continue independent safe work.

Phase 6: Final Integration, Validation, And Handoff

Use <N> gpt-5.5 xhigh agents in Phase 6.

Agent 1: Review the final diff against <plan-or-doc-1>.
Agent 2: Review the final diff against <plan-or-doc-2>.
Agent 3: Review docs for stale or contradictory truth.
Agent 4: Review public API and product-boundary risks.
Agent 5: Review validation output and identify missing required proof.
Agent 6: Review git state, generated files, secrets risk, unrelated changes, and safe commit readiness.

Integrate the Phase 6 findings and worker histories into one retained task. Reconcile blockers, validate for the active phase and commit the candidate. Remove this prompt's terminal worker branches/worktrees via guarded `--into-task` cleanup before final handoff; preserve unknown/unsafe state with a named blocker. Do not wait for a push to clean workers. The retained primary task remains; parent/upstream `dev_local` closeout and Internet publication still require their separate authority.

Final reporting must include the branch, worktree, commit hash if committed, validation status, completed scope, incomplete or blocked items if any, and the required one-sentence final state line naming the quality/state and where the work lives.
```

## Fill-In Guidance
- Replace `<N>` with the exact number requested by the user.
- Name each phase only if it adds clarity. Do not manufacture phases for small work.
- Keep each agent lane independently reviewable and bounded.
- Prefer current file paths and plan names over pasted summaries.
- Include live artifact proof only when the support claim requires it.
- End with explicit commit and handoff expectations.
