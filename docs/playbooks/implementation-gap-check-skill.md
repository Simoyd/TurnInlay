# Implementation Gap Check Skill

Use this prompting style after a substantial implementation lands and the user wants an honest, evidence-backed review of what did not reach 100% completion.

This is a prompting skill, not product authority. Repo docs, plans, code, tests, validation output, and git state remain the source of truth.

## Intent
- Review the current checkout state without mutation in read-only mode; get latest code only in durable gap-ledger/write mode.
- Dispatch parallel expert lanes for broad coverage.
- Compare landed work against the original requested plans, not just against the final commit message.
- Separate implemented work from documented-only, fake-server-only, source-only, unvalidated, or artifact-unproven work.
- Produce a new durable gap document that future agents can execute without rediscovering the same incomplete items.

## Modes
- Read-only review mode is for investigation, diagnosis, audit, or review requests where the user has not asked for durable documentation changes. It may inspect files and git state, but it must not create a task worktree, create or update a plan, edit docs, initialize submodules, stage, commit, push, merge, or otherwise mutate files. Report stale docs, missing evidence, and recommended edits in the response.
- Durable gap-ledger mode is for requests that explicitly ask to write findings into `plans/` or `docs/`, implement recommended documentation changes, or otherwise create a handoff artifact. It is write work and must follow `AGENTS.md` plus `worktree-flow`, including an active dated plan, manual blocker/bypass ledger, validation, and a local task-branch commit.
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
- In durable gap-ledger mode, load `worktree-flow` and use the thread's assigned exclusive WSL task worktree. If none exists, create one under `/home/operator/source/repos/worktrees` from fetched `origin/dev`.
- Do not edit in the protected root checkout, another agent's worktree, or directly on `main`/`dev` when in durable gap-ledger mode.
- Do not mutate files outside the repo or assigned worktree.
- In read-only review mode, do not fetch; state the reviewed checkout/ref if known and call out freshness as a residual risk. In durable gap-ledger mode, fetch latest `origin/dev` when feasible and integrate it into the assigned task branch before reviewing landed work when the task branch needs to carry the resulting docs.
- Keep all durable findings under `plans/` or `docs/`; avoid stray top-level notes. In read-only review mode, keep findings in the response only.
- Commit resulting docs to the local task branch after validation in durable gap-ledger mode unless a safe commit is blocked.
- Do not push or merge unless explicitly authorized.

## Six-Agent Review Pattern
Use six read-only `investigate` subagents when the implementation spans multiple product or proof surfaces. In this repo, `xhigh agent` shorthand means a read-only `investigate` subagent by default unless the user explicitly asks for write-capable implementation lanes or names a different agent type.

Agent 1: Runtime seam gap review.

Focus on route-first reductions, upstream/runtime seams, fallback deletion safety, normalized contracts, and artifact gates.

Agent 2: Locked incomplete work review.

Focus on the original incomplete-work plan categories and whether each is implemented, documented-only, validated, blocked, or still deferred.

Agent 3: Docs truth review.

Focus on stale or contradictory docs, historical plans that now need supersession banners, and front-door docs that route readers to outdated authority.

Agent 4: Validation review.

Focus on test-selection policy, commands actually run, live artifact proof, and skipped tests. Include CI evidence and package validation only when the active plan includes release/readiness scope. Include manual checks when the active plan or discussion queue makes them acceptance criteria.

Agent 5: Control/API/sample review.

Focus on public API impact, sample/reference boundary, debug chrome, sample defaults, direct control tests, and behavior drift. Treat public API minimization as current scope only when the active plan explicitly includes API stabilization.

Agent 6: Artifact/provenance review.

Focus on source-vs-artifact matrices, submodule state, custom sidecar proof, and unsupported artifact fail-closed behavior. Include release multi-RID proof and checksums/integrity only when the active plan explicitly includes release-sidecar scope.

## Reusable Prompt

This prompt is for durable gap-ledger mode. For read-only review mode, remove the worktree, plan-file, docs-update, validation-for-commit, and commit instructions, and require findings to be reported without file mutation.

```text
Get latest code in this thread's assigned task worktree only if this is durable gap-ledger/write mode, then run an implementation gap check for:

- <plan-or-doc-1>
- <plan-or-doc-2>

Before substantive work, read AGENTS.md in full, load `worktree-flow`, and follow repo authority. After every compact, compaction, resume, or context loss, reread AGENTS.md in full. This prompt is procedural only and does not replace repo authority.

Fetch latest origin/dev and integrate it into the assigned task branch before reviewing only in durable gap-ledger/write mode. In read-only mode, do not fetch; inspect the current checkout and report freshness risk. Do not edit in the protected root checkout, another workspace, main, or dev. Do not mutate files outside the repo or assigned worktree. If external mutation is required, report Blocked and provide a prompt for a separate outside-repo operator.

Dispatch 6 read-only `investigate` agents for the review, with `gpt-5.5` and `xhigh` reasoning when the tool exposes those controls:

Agent 1: Review runtime seam completion against the target plans and current code/tests/docs.
Agent 2: Review locked incomplete work categories against the target plans and current code/tests/docs.
Agent 3: Review docs truth and stale/contradictory historical plan language.
Agent 4: Review validation evidence, missing commands, skipped tests, live proof, CI, package, and manual checks.
Agent 5: Review control/API/sample cleanup, public surface minimization, and sample starter boundary.
Agent 6: Review source-vs-artifact, sidecar provenance, upstream submodule state, release artifact readiness, and unsupported-artifact fail-closed proof.

Each agent must return evidence-backed findings with implemented items, major incomplete gaps, file references where possible, and specific reasoning for why each gap is not 100% complete.

Synthesize the six reports into a new dated plan under plans/YYYY-MM-DD-implementation-gap-check-plan.md. The plan must include:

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
