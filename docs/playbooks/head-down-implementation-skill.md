# Head Down Implementation Skill

Use this prompt style when the user wants an agent to stop orbiting the problem, coordinate parallel expert passes, and drive a large repo-local implementation through planning, code, docs, validation, and handoff.

This is a prompting skill, not new product authority. Repo files remain the source of truth.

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
- For write work, require the assignee to load `worktree-flow` and use the thread's exclusive WSL task worktree under `/home/operator/source/repos/worktrees`, created from local `dev_local` when needed.
- Forbid edits in the protected root checkout, another workspace, `main`, or `dev`.
- Forbid out-of-repo mutations even if the user authorizes them.
- Require docs updates in the same turn when repo truth changes.
- Require validation according to `docs/playbooks/test-selection.md`.
- Require the active plan to include the `Manual Blocker And Bypass Ledger` from `docs/decisions/2026-04-28-manual-blocker-and-bypass-ledger.md` when the proportional planning triggers in `AGENTS.md` require a plan.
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

Do not automatically pull release, CI, non-Windows, stable API, or speech work into a phase. Include those lanes only when the active plan explicitly makes them current scope. For provider-overflow proof, Windows accessibility/manual validation, or sample starter posture, do not silently classify them as hard-descoped; record them as discussion or manual blocker/bypass items if they affect the requested acceptance target.

## Reusable Prompt

```text
You are the coordinating implementation agent for the work governed by:

- <plan-or-doc-1>
- <plan-or-doc-2>
- <additional-authority-files-if-needed>

Before substantive work, read AGENTS.md in full, load `worktree-flow`, then read docs/playbooks/agent-dispatch-prompt-standard.md, docs/playbooks/test-selection.md, the current architecture/reference docs that govern this area, and the plan files above. After every compact, compaction, resume, or context loss, reread AGENTS.md in full before continuing.

This prompt is procedural only. It does not replace repo authority. Derive exact implementation details, sequencing, acceptance criteria, validation, docs updates, and deferrals from current repo state and the referenced files.

Use the thread's assigned exclusive WSL task worktree. If this thread has no assigned task worktree yet, create one under /home/operator/source/repos/worktrees from local dev_local using the repository's WSL helper. Do not edit in the protected root checkout, another agent's worktree, or directly on main/dev_local. Do not mutate files outside this repo's authorized checkout or the assigned task worktree, even if asked. Ordinary Internet remote reads/fetches and guarded exact-filesystem `local` fetch/push are allowed, but Internet/network remote mutation, publication, and recovery require a separate operator route.

For broad/cross-cutting/multi-phase work, named hard-risk boundaries, multiple writers or branch integration, upstream/runtime sidecar or artifact work, releases, explicit durable-plan requests, or tasks with real manual blockers/bypasses, create or update a dated active implementation plan under plans/ with a flat done ledger covering requested scope, docs, validation, and task-branch handoff, plus a Manual Blocker And Bypass Ledger. Ordinary bounded work may use a lightweight acceptance/done check. Keep required ledgers current through every phase. Every substantive status report must say whether the manual blocker/bypass ledger is clear or name the open resource/decision/fallback items. Do not report Complete, Done, or No problems unless the Completion Integrity Gate passes against the user request, active plan or lightweight ledger, docs, validation output, git state, and manual blocker/bypass ledger when required.

If the work changes upstream OpenCode, do not stop after making the upstream commit and do not wait for a push. Record the clean local gitlink in parent HEAD, finish all parent code/docs/tests and required current-RID sidecar proof, run final local validation, and commit the parent handoff while retaining the assigned worktree. For OpenCodeAvalonia, generic local-only-gitlink prohibitions guard remote integration only; absent publication authority/credentials/reachability is not a local-phase blocker.

You must use <N> gpt-5.5 xhigh review agents in each phase below only when the user explicitly asks for repeated phase coverage. Choose `scout` for a bounded evidence gap/light review and `investigate` for deep/comprehensive/root-cause/max-confidence or hard-risk review; `xhigh` describes reasoning intent, not role. Do not assign implementation writes to read-only review lanes. For write-capable parallel implementation, use separate agent threads with separate task worktrees and task branches, each with a bounded file scope and its own ledger state. Those branches may be temporarily broken while work is in progress, but each handoff must be committed/validated, incomplete, or blocked. The coordinating agent remains responsible for synthesis, implementation decisions, branch integration, docs, validation, commits, manual blocker/bypass reconciliation, and final completion integrity. Subagent findings are evidence, not completion proof.

Phase 1: Current-State Rebaseline And Slice Design

Use <N> gpt-5.5 xhigh agents in Phase 1.

Agent 1: Audit <core area 1> from current code, tests, docs, and plans.
Agent 2: Audit <core area 2> from current code, tests, docs, and plans.
Agent 3: Audit <core area 3> from current code, tests, docs, and plans.
Agent 4: Audit docs and product-boundary truth for stale or contradictory claims.
Agent 5: Audit public API, compatibility, release, or host-boundary risk only when the active plan includes that scope; otherwise audit product-boundary risk for the requested engineering work.
Agent 6: Build the validation strategy from docs/playbooks/test-selection.md, including fast tests, affected risk groups, live proof, and timeout needs. Include pack/CI checks only when the active plan explicitly includes release/readiness scope; include manual checks when the active plan or discussion queue makes them acceptance criteria.

After Phase 1, update the active plan with integrated implementation order, assumptions, blockers, acceptance criteria, source-vs-artifact matrices when relevant, the flat done ledger, and the manual blocker/bypass ledger.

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
Agent 4: Reassess public API impact where needed for the requested feature; recommend API minimization only when the active plan explicitly includes API stabilization.
Agent 5: Review sample/reference behavior against the product boundary.
Agent 6: Review product-boundary, public-contract, and validation risk.

Update all affected docs in the same turn and validate focused tests plus relevant risk groups.

Phase 5: Locked-In Incomplete Work Closure

Use <N> gpt-5.5 xhigh agents in Phase 5.

Agent 1: Review closure, block, or deferral state for <incomplete category 1>.
Agent 2: Review closure, block, or deferral state for <incomplete category 2>.
Agent 3: Review release/readiness work only when the active plan includes release/readiness scope; otherwise verify it remains future-only and not a hidden dependency.
Agent 4: Review docs truth reconciliation.
Agent 5: Review compatibility, host-boundary, or API guidance only when the active plan includes it; otherwise verify no current item depends on it.
Agent 6: Review accessibility and validation criteria only when the active plan includes it; otherwise verify the requested work does not claim accessibility/release readiness and record any Windows-only manual proof need as discussion rather than silently descoping it.

If any area remains too large, manually blocked, or dependent on a fallback/bypass, mark it explicitly as Incomplete or Blocked in the active plan with remaining work, evidence, and a manual blocker/bypass ledger row.

Phase 6: Final Integration, Validation, And Handoff

Use <N> gpt-5.5 xhigh agents in Phase 6.

Agent 1: Review the final diff against <plan-or-doc-1>.
Agent 2: Review the final diff against <plan-or-doc-2>.
Agent 3: Review docs for stale or contradictory truth.
Agent 4: Review public API and product-boundary risks.
Agent 5: Review validation output and identify missing required proof.
Agent 6: Review git state, generated files, secrets risk, unrelated changes, and safe commit readiness.

Integrate the Phase 6 findings. Reconcile the manual blocker/bypass ledger. Run the Completion Integrity Gate. Commit the final completed state locally unless a safe blocker exists. Do not push the task branch or mutate an Internet remote. Do not close into parent/upstream local `dev_local` unless separately authorized or the user says bare `push it` after the task commit.

Final reporting must include the branch, worktree, commit hash if committed, validation status, completed scope, incomplete or blocked items if any, and the required one-sentence final state line naming the quality/state and where the work lives.
```

## Fill-In Guidance
- Replace `<N>` with the exact number requested by the user.
- Name each phase only if it adds clarity. Do not manufacture phases for small work.
- Keep each agent lane independently reviewable and bounded.
- Prefer current file paths and plan names over pasted summaries.
- Include live artifact proof only when the support claim requires it.
- End with explicit commit and handoff expectations.
