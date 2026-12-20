# Implementation Gap Check Skill

> Historical maintainer procedure, not instructions for this distribution. See [Contributing](../../CONTRIBUTING.md).

Use this prompting style after a substantial implementation lands and the user wants an honest, evidence-backed review of what did not reach 100% completion.

This is a prompting skill, not product authority. Repo docs, plans, code, tests, validation output, and git state remain the source of truth.

## Intent
- Review the current checkout state without mutation in read-only mode; acquire required candidate evidence only in authorized durable evidence/docs mode.
- Dispatch parallel expert lanes for broad coverage.
- Compare landed work against the original requested plans, not just against the final commit message.
- Separate implemented work from documented-only, fake-server-only, source-only, unvalidated, or artifact-unproven work.
- When durable documentation is requested, record actionable gaps in the relevant owning docs so future agents need not rediscover them; do not automatically create a formal plan.

## Modes
- Read-only review mode is for investigation, diagnosis, audit, or review requests where the user has not asked for durable documentation changes. It may inspect files and git state, but it must not create a task worktree, create or update a plan, edit docs, initialize submodules, stage, commit, push, merge, or otherwise mutate files. Report stale docs, missing evidence, and recommended edits in the response.
- Durable evidence/docs mode is for requests to write findings, correct documentation, or create a handoff artifact. It follows `AGENTS.md` and `worktree-flow`, with a lightweight acceptance checklist, actual blocker/proof records, validation, and a local task-branch commit. An explicit formal-plan request uses the configured planning role; an ordinary documentation correction does not require a new plan or design switch.
- If read-only review mode discovers that the next honest step is a durable ledger or docs correction, stop at recommendations unless the user explicitly asks for implementation.

## Required Style
- Be direct and skeptical without being theatrical.
- Prefer `incomplete`, `blocked`, `under-proven`, and `documented but not validated` over vague status language.
- Require specific reasoning for every gap: name the expected done state, the current evidence, and the missing proof.
- Do not let subagent reports become completion proof. The coordinator owns synthesis and the final gap ledger.
- Do not ask the user to decide routine route names, test selection, or file extraction boundaries. Ask only when a real product/release/compatibility choice is discovered.
- If the active plan hard-descopes release, CI, non-Windows, stable API, or speech work, do not report those as current gaps. Do not silently hard-descope provider-overflow proof, Windows accessibility/manual validation, or sample starter posture unless the active plan explicitly says so; report those as discussion or manual blocker/bypass items when they affect acceptance.

## Required Repo Guardrails
- Read `AGENTS.md` in full first and reread it after every compact, compaction, resume, or context loss.
- In read-only review mode, do not mutate files and do not create a task worktree solely for the review.
- In durable evidence/docs mode, load `worktree-flow` and use the assigned exclusive WSL task workspace, including terminal/quiescent sequential transfer. Allocate from local `dev_local` only if none is assigned; do not fork a new primary workspace because the thread changed.
- Do not edit in the protected root checkout, another agent's worktree, or directly on `main`/`dev_local` when in durable evidence/docs mode.
- Do not mutate files outside the repo or assigned worktree.
- In read-only review mode, do not fetch; state the reviewed checkout/ref if known and call out freshness as a residual risk. In durable evidence/docs mode, compare with current local `dev_local` and prepare any required true divergence as a real two-parent task-branch merge before reviewing landed work, under existing integration authority. Ordinary reads/fetches may inform evidence, but they do not change that authority.
- Keep all durable findings under `plans/` or `docs/`; avoid stray top-level notes. In read-only review mode, keep findings in the response only.
- Commit resulting docs to the local task branch after validation in durable evidence/docs mode unless a safe commit is blocked.
- Do not push or merge unless explicitly authorized.

## Risk-Scaled Review Pattern

Use independent read-only lanes only for named evidence gaps or hard-risk seams. A bounded gap or light review uses `scout`; deep/comprehensive/root-cause/max-confidence or hard-risk review uses `investigate`. Multiple product surfaces, file count, or unfamiliarity alone do not require a fixed lane count.

Useful lane scopes, selected only when applicable, include:

- runtime seams, fallback safety, normalized contracts, and artifact gates;
- locked incomplete work against original requirements;
- documentation truth and authority routing;
- validation evidence, skipped tests, CI/package/manual proof when in scope;
- control/API/sample boundary behavior;
- source, submodule, sidecar, and artifact provenance.

Use one lane per materially distinct risk/evidence seam, complete one initial wave, consolidate findings by mechanism, and target re-review after fixes. Use six lanes only when the user explicitly requests six or the coordinator identifies six genuinely distinct hard-risk/evidence seams and records why.

## Reusable Prompt

This prompt is for authorized durable evidence/docs mode. For read-only review mode, remove worktree, artifact-write, docs-update, validation-for-commit, and commit instructions; require findings without mutation. Formal planning remains a separately selected mode under the configured role's ownership.

```text
Inspect the appropriate current candidate in the assigned task worktree if this is durable evidence/docs mode, then run an implementation gap check for:

- <plan-or-doc-1>
- <plan-or-doc-2>

Before substantive work, read AGENTS.md in full, load `worktree-flow`, and follow repo authority. After every compact, compaction, resume, or context loss, reread AGENTS.md in full. This prompt is procedural only and does not replace repo authority.

In durable evidence/docs mode, compare the assigned branch with local dev_local and handle required candidate integration under existing authority; preserve real two-parent history for divergence. In read-only mode, do not fetch; inspect the current checkout and report freshness risk. Do not edit in the protected root checkout, another workspace, main, or dev_local. Do not mutate files outside the repo or assigned worktree. Write mode alone does not authorize shared/protected ref updates, publication, or cleanup; use the separately authorized guarded routes. Internet/network remote mutation remains operator-owned.

Dispatch only the read-only review lanes justified by named evidence gaps or hard-risk seams. Use `scout` for one bounded question and `investigate` for deep/comprehensive/root-cause/max-confidence or hard-risk coverage. Include requested model/reasoning intent separately when the tool exposes those controls. Possible lane scopes are runtime seams, locked incomplete work, docs truth, validation evidence, control/API/sample boundaries, and artifact provenance; omit irrelevant lanes and do not impose a fixed count without explicit user direction or distinct recorded risks.

Each agent must return evidence-backed findings with implemented items, major incomplete gaps, file references where possible, and specific reasoning for why each gap is not 100% complete.

Synthesize the review evidence into the relevant owning repository documentation. If the user explicitly requested a formal gap plan, use the configured planning role and its artifact rules instead; do not make an ordinary docs correction depend on that mode. Record:

- review method
- current completion judgment
- major remaining gaps
- evidence paths
- specific reasoning for each incomplete item
- updated work ledger
- recommended next order
- validation gaps and exact commands where relevant
- completion-integrity note that this gap check does not itself close the gaps

If this review introduces a reusable prompting pattern, add or update docs/playbooks/implementation-gap-check-skill.md. Update durable docs if current repo truth changes.

Validate docs-only changes with git diff/status review at minimum. Commit the completed docs to the local task branch unless a safe commit is blocked. Do not push or merge unless explicitly authorized.

Final reporting must list the major gaps or incomplete works with specific reasoning, validation status, branch/worktree/commit if committed, and end with one single-sentence state line naming quality/state and where the work lives.
```

## Gap Reasoning Template
For every gap, capture:

```text
Gap: <short name>
Expected done state: <what the original plan required>
Current evidence: <what landed, with file refs>
Missing proof: <test/artifact/docs/API decision/live validation that is absent>
Why not complete: <one direct explanation>
Next closure step: <specific action>
```

## Completion Rules
- A docs-only clarification can close stale documentation, but it cannot close implementation, validation, artifact, or release proof gaps.
- Fake-server tests can prove client behavior, but they cannot prove supported runtime availability.
- Source inspection can prove code exists, but it cannot prove the supported custom sidecar contains it.
- A local/current-RID artifact can prove dev-path behavior, but it cannot prove multi-RID release readiness.
- A CI workflow file can prove CI is configured, but it cannot prove CI has run successfully.
- Accessibility criteria can close a documentation gap, but not manual assistive-technology validation.
