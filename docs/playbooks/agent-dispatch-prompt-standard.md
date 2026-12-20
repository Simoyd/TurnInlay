# Agent Dispatch Prompt Standard

> Historical maintainer procedure, not instructions for this distribution. See [Contributing](../../CONTRIBUTING.md).

This note defines the repo-standard shape for Codex and sub-agent prompts.

Current workflow correction, updated 2026-08-23: every write dispatch routes ordinary agents through parent `dev_local` plus permanent upstream filesystem `local` and states **no agent Internet mutation**. Reads/fetches and guarded exact-`local` fetch/push remain available. Older `origin/dev`, automatic publication, or Internet-closeout wording is superseded operator-route history.

## Core Rule
A dispatch prompt is procedural scaffolding, not new product authority.

The assignee should be told how to work, not what the product truth is. Current repo docs, plans, and code remain the authority.

Dispatch prompts should point to durable files instead of copying detailed plans, findings, acceptance criteria, or product decisions into the prompt body. Duplicating repo truth in a prompt creates drift and code knots when the file authority changes or when multiple agents receive slightly different pasted context.

## What Every Dispatch Should Do
1. tell the assignee to read `AGENTS.md` in full first and reread it in full after every compact, compaction, resume, or context loss
2. point the assignee to the current repo authority docs for the owned area
3. say that the prompt is procedural only and does not replace repo authority
4. for read-only investigation or review work, forbid file mutation and do not require a task worktree, plan file, docs update, or commit unless the user explicitly asks for implementation
5. for write work, require `worktree-flow` and the coordinator-assigned exclusive task workspace; allocate from local `dev_local` only when no workspace is assigned, not merely because the worker is a new thread. Prohibit protected-root/product edits, concurrent writers in one workspace, and unrelated/external mutations
6. retain task ownership across sequential terminal/quiescent transfers; identify one retained destination for parallel workers and require their coordinator-owned same-prompt integration/cleanup
7. require one owned work unit with a clear boundary
8. name the assigned execution phase: direct build/final QA completes the unit end to end with docs, validation, and a local commit; coordinated source delivers the substantial foundation and transfers ordinary finishing work/unrun proof as required QA starting issues, not final acceptance; upstream-only commits are not a complete foundation and publication is never a local-proof prerequisite
9. require a flat done ledger or acceptance check for the owned unit before final reporting
10. follow `AGENTS.md`'s planning/evidence rule: use a lightweight acceptance checklist for ordinary implementation, respect configured formal-plan ownership, and record actual blockers/proof in owning docs without creating a plan prerequisite
11. require explicit blocker, bypass/fallback, and incomplete-work notes if the unit cannot close fully
12. require the final response to end with one single-sentence state line naming the quality/state and where the work lives when reporting branch, worktree, commit, push, merge, cleanup, blocked, incomplete, or handoff state
13. require `Blocked` reporting plus a prompt for a separate outside-repo agent or operator when requested work needs mutation outside the allowed repo/worktree boundary
14. forbid `No problems`, `complete`, `done`, or equivalent clean wording unless every requested item is implemented, validated, documented, safely handed off, explicitly out of scope, and free of unresolved manual blocker/bypass rows
15. require the future-consideration promotion gate when future/deferred/speculative/historical/external/transient items could change scope, routing, validation, APIs, docs, or completion criteria

## What Every Dispatch Should Avoid
- Do not paste long implementation checklists when those checklists already exist in a plan.
- Do not restate detailed findings or decisions from docs except as a brief pointer to the owning file.
- Do not create a second source of truth for scope, acceptance criteria, or deferrals inside the prompt.
- Do not make a prompt so self-contained that the assignee can skip the repo files.
- Keep prompts short enough that file authority remains the working context.
- Do not create a second task worktree in the same thread because a follow-up request changed scope or documentation needs updating.
- Do not share a worktree between concurrent writers. Sequential reuse requires explicit ownership transfer after the previous writer is terminal/quiescent and fresh path/branch/status checks.
- Do not fork a second primary workspace for an existing task. Useful parallel workers may receive isolated workspaces, but these are temporary and must be integrated and cleaned by the coordinator during the same prompt.
- Do not leave completed work only in a worktree directory; the branch commit is the durable authority.
- Do not treat a commit or directionally useful progress as completion when requested scope remains unfinished.
- Do not hide missing credentials, missing sidecar artifacts, skipped manual validation, or fallback/bypass behavior in chat only; require durable evidence in owning docs, or an existing plan when the active role may maintain it.
- Do not instruct agents to move into the root checkout or another agent's worktree to check out branches, switch branches, edit, resolve conflicts, merge, commit, or advance a task.
- Keep normal edits inside the assigned task workspace. The coordinator's own terminal worker lifecycle uses the guarded consolidation route; it does not authorize mutation of unrelated workspaces or external data.
- Do not instruct agents to clean up user-profile caches, sidecar caches, global tool config, sibling repos, temp handoff folders, or other out-of-repo paths from this repo context.
- If external mutation is required, instruct the repo agent to report `Blocked` and provide a prompt for a separate outside-repo agent or operator.
- Do not instruct agents to mutate an Internet remote. Bare `push it` means guarded upstream-filesystem then parent local closeout, not branch push or implicit publication.
- For upstream work, route ordinary helpers through the permanent bare filesystem authority: short upstream task branch, every outgoing gitlink contained by upstream `dev_local`, then parent `dev_local`, with no Internet mutation. Protected-root bootstrap activation remains a later operator command, not a task/QA action.
- Do not instruct agents to close into local `dev_local` unless the user explicitly requested closeout or gave the bare `push it` instruction after that agent created a task-branch commit.
- Do not defer integrated worker cleanup until `dev_local`: the standing worker-only authority uses `--into-task` containment in the retained task, with exact ownership, cleanliness and artifact/submodule guards. Retained primary-task cleanup still needs separate closeout authority. If a guard fails, require the exact retained-state blocker rather than silently leaving workers behind.
- Do not let branch/worktree closeout responses end without a single-sentence final state line that a truncated client can show as the handoff state.
- Do not let future-looking, deferred, maybe-someday, research-only, historical, external/upstream-owned, or transient conversational items silently become current scope; use `docs/playbooks/future-consideration-promotion-gate.md`, default to non-promotion, and continue unaffected work. Block only a required path with a genuine unresolved current decision.

## Model And Reasoning Defaults
- default sub-agent model: `gpt-5.5`
- default planning, architecture, agent workflow policy, repository operating policy, branch/worktree authority, completion-integrity, filesystem-boundary, merge/cleanup, and subagent dispatch reasoning level: `xhigh`
- default normal implementation reasoning level: `high`

Choose role from purpose and reach: the write owner implements/repairs/validates, `scout` answers one bounded evidence gap or light review, and `investigate` handles deep/comprehensive/root-cause/max-confidence or hard-risk read-only work. Choose model/reasoning depth separately. If the tool exposes explicit controls, set them deliberately; otherwise include requested reasoning intent in the prompt without changing roles merely because the user said `high` or `xhigh`.

## Default Shape
Use `Goal / Context / Constraints / Done when / Validation / Handoff` as the default mental template. Keep the prompt procedural and route detailed product facts to durable files.

Every dispatch should include:

1. goal and mode
2. context and authority surfaces
3. constraints and filesystem/worktree boundaries
4. done-when or acceptance criteria
5. validation or evidence expectation
6. handoff expectation
7. blocker/bypass reporting expectation
8. final one-sentence state line expectation when branch/worktree/commit/push/merge/cleanup/blocked/incomplete/handoff state is reported

## Read-Only Dispatch Shape
- State the review or investigation goal and `Mode: read-only investigation` or `Mode: read-only review`.
- Tell the assignee to read `AGENTS.md` in full and treat the prompt as procedural only.
- Name the exact repo paths or docs they may inspect.
- Forbid mutation explicitly, including fetch, build/test output, package restore, submodule initialization, sidecar setup, worktree creation, plan edits, docs edits, staging, commits, pushes, merges, and cleanup.
- Ask for verdict, evidence references, risks, blockers, and recommended next action.
- If blockers or bypasses are discovered, ask for recommended future ledger rows in chat only.
- Do not require a task worktree, active plan, ledger update, docs update, validation-for-commit, commit, or coordinator completion claim.

### Read-Only Template

```text
Read the repo instructions first and obey them.
Mode: read-only investigation.
Reasoning intent: gpt-5.5/xhigh when reviewing workflow policy, architecture, safety, branch/worktree authority, completion integrity, or other high-uncertainty areas.
Owned scope:
<specific bounded review lane>
Out of scope:
<explicit exclusions; forbid implementation and all mutation>
Context:
<only the relevant facts from the coordinator>
Files/areas to inspect first:
<specific paths, globs, APIs, docs, logs, or commands that do not mutate>
Questions to answer:
1. <specific question>
2. <specific question>
3. <specific question>
Constraints:
- Do not broaden scope.
- Do not mutate files, fetch, build, test, restore, initialize submodules, create worktrees, edit plans/docs, stage, commit, push, merge, or clean up.
- Do not claim completion for the coordinator.
- If blocked, report the exact blocker and next honest action.
Expected output:
- verdict
- evidence with file/path/line references where possible
- risks
- blockers
- recommended next action
```

## Write Dispatch Shape
- State the implementation goal and `Mode: write work`.
- Tell the assignee to read `AGENTS.md` in full, load `worktree-flow`, use current repo authority, and treat the prompt as procedural only.
- Require the coordinator-assigned exclusive task worktree; create one under `$HOME/source/repos/worktrees` from local `dev_local` only if no workspace is assigned. Name terminal/quiescent transfer evidence for sequential owners and the retained integration destination for parallel workers.
- Require root/branch/status verification before edits.
- Prohibit protected-root edits, other workspaces, direct `main`/`dev` edits, and out-of-repo mutation.
- Assign one owned work unit with clear file/product boundary.
- Use the canonical planning/evidence rule in `AGENTS.md`; do not copy category-based plan triggers or instruct build to create/maintain a formal plan. Read a designated plan when one exists.
- Require a lightweight acceptance check and durable evidence appropriate to the assigned phase, without relaxing final docs, validation, blocker reporting, completion integrity, or local commit requirements.
- Require docs updates when behavior/policy changes, honest validation, local task-branch commit for completed work, blocker/bypass reporting, completion-integrity audit, and the final one-sentence state line.

When a designated plan exists, name it as scope evidence and respect its ownership. Otherwise derive the task from the user request and current authority; complexity alone does not require creating a plan or switching primaries. Keep dispatch text procedural rather than duplicating detailed authority.

Commit completed direct-build/QA work to the local task branch after validation; preserve coordinated source candidates with their pending QA explicitly identified. For upstream work, use a short hyphenated upstream branch and a local parent candidate recording the clean gitlink. Connect the complete parent foundation; final build/QA must finish the parent unit and sidecar proof without waiting for publication. A separately authorized bare `push it` integrates upstream history into permanent filesystem `local/dev_local`, proves every outgoing gitlink, then integrates parent `dev_local`, aligns the root, and cleans only after dual containment. Agents never mutate Internet remotes; later human publication remains upstream first and parent second.

Before ending the prompt that used parallel writers, their coordinator must preserve and integrate worker commits into the retained task, validate for its phase, preserve required evidence and remove its terminal worker branches/worktrees through `agent-cleanup-task-worktree.sh --into-task`. This standing worker-only cleanup does not authorize `dev_local` integration or publication; source/submodule/artifact blockers remain fail-closed.

### Write Template

```text
You own <work unit> for this pass.

Before substantive work, read `AGENTS.md` in full, load `worktree-flow`, and then read the current repo docs, any designated plan, and code that govern this area. After every compact, compaction, resume, or context loss, reread `AGENTS.md` in full before continuing. This prompt is procedural only; it does not replace repo authority. Derive the exact implementation, sequencing, and validation details from the referenced files and current repo state.

For write work, use the coordinator-assigned exclusive WSL task worktree. Allocate under `$HOME/source/repos/worktrees` from local `dev_local` only if no workspace is assigned. A new thread does not require a new primary worktree: sequential transfer requires a terminal/quiescent prior writer and fresh ownership preflight. Concurrent writers require separate worktrees/branches and stable scopes. The coordinator owns integration into one retained task and guarded same-prompt removal of its terminal workers under AGENTS.md's standing cleanup authority. Keep normal edits, conflicts and commits inside the assigned workspace; no protected-root or direct main/dev_local edits, unrelated workspace mutation or external cleanup. Guarded root registration maintenance is not ref integration. Internet mutation/publication remains operator-owned. The task branch commit is durable authority.

Follow the assigned phase and the planning/evidence rule in AGENTS.md. Direct build owns end-to-end completion with a lightweight acceptance checklist, required docs/proof, and a local task commit. Do not create or maintain a formal plan contrary to the active role. In an explicitly coordinated source pass, supply every substantial capability and central connection, preserve the candidate, and transfer ordinary finishing issues/unrun proof as required QA Starting Issues. QA owns final acceptance and retains the major-gap human checkpoint. Do not mistake scaffolding for a foundation or source readiness for completed validation.

Use docs/playbooks/future-consideration-promotion-gate.md. Inspect the current user request, authority docs, and any designated plan; if they do not promote a speculative/historical/external/transient item, keep it out of scope and continue unaffected work. Block only a required path that depends on a genuine unresolved current contract or scope decision. Record actual promotion decisions durably without requiring a new formal plan. After context loss, re-establish scope from current authority rather than reviving transient future ideas.

Record completion-affecting manual/resource/policy/bypass items in owning repository documentation, or an existing plan when the active role may maintain it, and summarize their status in the handoff. Keep explicit scoped manual-QA confirmation. For any fallback, dev-only path, source-only proof, fake-server proof, local fixture, skipped test, or capability gate, record what it proves and does not prove. Do not call a final requirement complete unless it is satisfied or the user explicitly accepts the narrower scope; document form never substitutes for proof.

Before reporting, audit the phase's acceptance checklist and blocker/proof evidence against the actual diff, docs, validation output, and git state. Final completion requires the whole requested unit to be implemented, validated, documented, and safely handed off or explicitly out of scope. A complete coordinated source assignment reports READY_FOR_QA with pending QA, not product completion. If the assigned phase is unfinished or blocked, say so and name the remaining work.

If you hit a real blocker or dependency, make it explicit and durable in the repo. Record what is blocked, what was finished, what remains, and the next honest step.

If the blocker is that the requested work requires a file mutation outside the allowed repo/worktree boundary, do not perform the mutation. Report `Blocked`, name the path or resource if known, and provide a concise prompt for a separate outside-repo agent or operator to perform that work.

In the final response, you may include detailed status first, but the very last line must be one sentence that states the quality/state and where the work lives now, for example committed on the local task branch with branch/worktree or commit, locally contained in `dev_local` with cleanup state, or blocked/incomplete with the blocker and current work location.
```
