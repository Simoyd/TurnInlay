# Agent Dispatch Prompt Standard

This note defines the repo-standard shape for Codex and sub-agent prompts.

Current workflow correction, 2026-08-22: every write dispatch must route ordinary agents through local `dev_local` and state **no agent remote mutation**. Remote reads/fetches, dependency acquisition, Bash, web, native LSP, and the .NET LSP broker remain available. Any older `origin/dev`, automatic publication, or agent remote-closeout wording retained below is superseded operator-route history and must not be copied into a current agent prompt.

## Core Rule
A dispatch prompt is procedural scaffolding, not new product authority.

The assignee should be told how to work, not what the product truth is. Current repo docs, plans, and code remain the authority.

Dispatch prompts should point to durable files instead of copying detailed plans, findings, acceptance criteria, or product decisions into the prompt body. Duplicating repo truth in a prompt creates drift and code knots when the file authority changes or when multiple agents receive slightly different pasted context.

## What Every Dispatch Should Do
1. tell the assignee to read `AGENTS.md` in full first and reread it in full after every compact, compaction, resume, or context loss
2. point the assignee to the current repo authority docs for the owned area
3. say that the prompt is procedural only and does not replace repo authority
4. for read-only investigation or review work, forbid file mutation and do not require a task worktree, plan file, docs update, or commit unless the user explicitly asks for implementation
5. for write work, require the assignee to load `worktree-flow` and use the thread's exclusive WSL task worktree, creating one under `/home/operator/source/repos/worktrees` from local `dev_local` when the thread does not already have one, prohibit edits in the protected root checkout, other workspaces, or directly on `main`/`dev_local`, and forbid all out-of-repo file mutations even when the user requests or authorizes them
6. require the thread to keep using its assigned task worktree until the user asks to merge, end, or explicitly switch
7. require one owned work unit with a clear boundary
8. require end-to-end completion inside that boundary, including docs when behavior/policy changes, validation, and a commit to the task branch for write work; for upstream tasks, explicitly require the worker to continue past the local upstream commit through the complete parent implementation, sidecar proof, validation, and local parent handoff without waiting for publication
9. require a flat done ledger or acceptance check for the owned unit before final reporting
10. require a dated plan and `Manual Blocker And Bypass Ledger` for broad/cross-cutting/multi-phase work, named hard-risk boundaries, multiple writers or branch integration, upstream/runtime sidecar or artifact work, releases, explicit durable-plan requests, or tasks with real manual blockers/bypasses, with either `clear` status or concrete open resource/decision/fallback rows in every substantive status/final report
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
- Do not share, borrow, or reuse another thread's task worktree for write work; each thread owns its own workspace.
- Do not create a new independent workspace inside an existing thread. If the user wants separate workspace ownership, they will open a new context and that context will create its own worktree.
- Do not leave completed work only in a worktree directory; the branch commit is the durable authority.
- Do not treat a commit or directionally useful progress as completion when requested scope remains unfinished.
- Do not hide missing credentials, missing sidecar artifacts, skipped manual validation, or fallback/bypass behavior in chat only; require the active plan ledger to record it.
- Do not instruct agents to move into the root checkout or another agent's worktree to check out branches, switch branches, edit, resolve conflicts, merge, commit, or advance a task.
- Do not instruct agents to mutate files outside this repo's authorized checkout or the assigned task worktree; user permission is not an override.
- Do not instruct agents to clean up user-profile caches, sidecar caches, global tool config, sibling repos, temp handoff folders, or other out-of-repo paths from this repo context.
- If external mutation is required, instruct the repo agent to report `Blocked` and provide a prompt for a separate outside-repo agent or operator.
- Do not instruct agents to mutate any remote. A bare `push it` after the task commit means validated local closeout to `dev_local`, not a branch push or implicit publication.
- Do not instruct agents to close into local `dev_local` unless the user explicitly requested closeout or gave the bare `push it` instruction after that agent created a task-branch commit.
- Do not instruct agents to clean up or remove a task worktree before local `dev_local` containment, exact ownership, cleanliness, and artifact/submodule safety are proven; if cleanup is not authorized or safe, require the agent to state that it was not performed.
- Do not let branch/worktree closeout responses end without a single-sentence final state line that a truncated client can show as the handoff state.
- Do not let future-looking, deferred, maybe-someday, research-only, historical, external/upstream-owned, or transient conversational items silently become current scope; route ambiguous cases to `docs/playbooks/future-consideration-promotion-gate.md` and ask before promotion.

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
- Require the thread's assigned exclusive task worktree; create one under `/home/operator/source/repos/worktrees` from local `dev_local` only if the thread has none.
- Require root/branch/status verification before edits.
- Prohibit protected-root edits, other workspaces, direct `main`/`dev` edits, and out-of-repo mutation.
- Assign one owned work unit with clear file/product boundary.
- Require an active dated plan, flat done ledger, and `Manual Blocker And Bypass Ledger` for broad/cross-cutting/multi-phase work, named hard-risk boundaries, multiple writers or branch integration, upstream/runtime sidecar or artifact work, releases, explicit durable-plan requests, or tasks with real manual blockers/bypasses.
- Allow ordinary bounded work to use a lightweight done/acceptance check instead of plan/ledger ceremony without relaxing docs, validation, blocker reporting, completion integrity, or local commit requirements.
- Require docs updates when behavior/policy changes, honest validation, local task-branch commit for completed work, blocker/bypass reporting, completion-integrity audit, and the final one-sentence state line.

For complex work, the prompt should name the plan file that owns the details and instruct the assignee to execute that plan. The plan, not the prompt, should carry detailed sequencing, findings, decisions, and done-when criteria.

### Write Template

```text
You own <work unit> for this pass.

Before substantive work, read `AGENTS.md` in full, load `worktree-flow`, and then read the current repo docs, plan file, and code that govern this area. After every compact, compaction, resume, or context loss, reread `AGENTS.md` in full before continuing. This prompt is procedural only; it does not replace repo authority. Derive the exact implementation, sequencing, and validation details from the referenced files and current repo state.

For write work, use the thread's assigned exclusive WSL task worktree. If the thread has no assigned task worktree yet, create one under `/home/operator/source/repos/worktrees` from local `dev_local` using the repository's WSL helper. Do not switch to a new worktree in the same thread unless the user explicitly asks. Do not share, borrow, or reuse another thread's task worktree for write work. If the user wants a separate workspace, they will open a new context and that context will create its own worktree from local `dev_local`. Do not edit, patch, format, merge, resolve conflicts, commit, switch branches, or check out branches from the protected root checkout or another workspace. Do not edit directly on `main` or `dev_local`. Do not mutate files outside this repo's authorized checkout or assigned task worktree. Ordinary reads/fetches are allowed, but no agent may mutate a remote or invoke operator publication/recovery. Treat the worktree as an execution sandbox and the task branch commit as the durable authority.

Commit completed work to the local task branch after validation. Do not leave completed write work only in the task worktree. For upstream source work, commit the clean `upstream/opencode` task branch, record it in a local parent candidate, finish every required parent caller/contract/test/doc and current-RID sidecar proof, run final local validation, and create the parent handoff commit without publication; retain the assigned worktree while that gitlink remains local-only. In this repo, generic unpublished-gitlink commit prohibitions apply to parent remote integration, not those required local commits. Missing push authorization, publication credentials, network access, or remote reachability is `not requested`/not applicable during local implementation and must not stop the worker or produce `Blocked`/`Incomplete`. If validation fails after an otherwise complete change, document the failure and still commit the best complete task state unless a safe commit is blocked by secrets, unrelated user changes, unresolved conflicts, or out-of-scope files. Do not push task branches to the server unless the user explicitly asks to push that specific branch. Do not merge back to remote `dev` unless the user explicitly asks for merge-to-dev or says `push it` with no other context after this agent has created a task-branch commit. If the user says merge to `dev` or gives that bare `push it` instruction, finish validation first, automatically publish/verify every outgoing local-only upstream gitlink on the exact safe task-scoped `Simoyd/opencode` branch without another permission question, then treat the parent target as remote `origin/dev`; classify both ancestry directions, skip parent push for equal/already-contained tips, fast-forward push only when `origin/dev` is an ancestor of the task branch, and stop for intent review on true divergence. Before protected-root fast-forward for a changed gitlink, explicitly fetch and verify that commit in the initialized root submodule, then align it. After remote containment is proven, run root-sync review and cleanup. Do not clean up the task worktree for any other handoff unless the user explicitly confirms cleanup; state that the task worktree has not been cleaned up.

Current closeout instruction: do not mutate remotes. A final changed upstream gitlink is valid for local implementation/commit but requires an operator publication/durability handoff before local integration or cleanup. When separately authorized after validation, compare the task with local dev_local, prepare true divergence as a real two-parent merge in the task branch, fast-forward the clean protected-root dev_local only when ancestor-safe, and clean up only after local containment plus artifact/submodule proof.

Work the assigned unit end to end within its owned scope. Inspect the current state, derive a flat done ledger from the user request and active plan or lightweight task notes, and create/update the active plan's `Manual Blocker And Bypass Ledger` when proportional planning triggers apply. Make the necessary repo-local changes inside the task worktree, keep docs current in the same turn when behavior or policy changes, carry the unit through the strongest honest validation you can justify, and commit completed work to the task branch. Do not stop at analysis, scaffolding, TODOs, or partial progress if more real completion is possible inside the scope.

Do not promote future-looking, deferred, maybe-someday, research-only, historical, external/upstream-owned, or transient conversational items into active implementation scope, current gaps, roadmap obligations, public API or compatibility promises, validation requirements, current-plan routing, or completion criteria unless the user explicitly makes them current scope. If the plan/API/code/docs/validation/routing/completion criteria would differ depending on such an item, stop and ask, then record any promotion decision durably during write work. After compact, compaction, resume, or context loss, only the explicit current user request, current authority docs, and active plan count as scope unless the user explicitly re-promotes transient future context.

For work that requires a plan under the proportional planning triggers, every substantive status and final report must say either `Manual blocker/bypass ledger: clear.` or name the open manual/resource/policy/bypass items. If a credential, provider account, tool install, custom sidecar artifact, manual validation, external mutation, or product decision is needed and unavailable, record it in that ledger. If you use a fallback, dev-only path, source-only proof, fake-server proof, local fixture, skipped test, or capability gate, record what it proves and what it does not prove. Do not call the requested item complete unless the real requirement is satisfied or the user explicitly accepts the narrower scope.

Before final reporting, audit the done ledger and manual blocker/bypass ledger against the actual diff, docs, validation output, and git state. Use clean wording such as `Complete`, `Done`, or `No problems` only if every requested item is implemented, validated, documented, safely handed off, explicitly out of scope, and has no unresolved manual blocker/bypass row. If any requested work remains unfinished, unvalidated, undocumented, unsafe to commit, blocked on a manual resource, or uncertain, report `Incomplete` or `Blocked` instead.

If you hit a real blocker or dependency, make it explicit and durable in the repo. Record what is blocked, what was finished, what remains, and the next honest step.

If the blocker is that the requested work requires a file mutation outside the allowed repo/worktree boundary, do not perform the mutation. Report `Blocked`, name the path or resource if known, and provide a concise prompt for a separate outside-repo agent or operator to perform that work.

In the final response, you may include detailed status first, but the very last line must be one sentence that states the quality/state and where the work lives now, for example committed on the local task branch with branch/worktree or commit, pushed to `origin/dev` with remote commit and cleanup state, or blocked/incomplete with the blocker and current work location.
```
