# Agent Dispatch Prompt Standard

Dispatch prompts are procedural scaffolding, not product or workflow authority. Point assignees to `AGENTS.md`, current decisions, the active plan, and relevant code instead of copying detailed policy into prompts.

## Every Dispatch

1. Require the assignee to read `AGENTS.md` in full and reread it after context loss.
2. State the mode and one bounded owned work unit.
3. Point to the current authority and active plan rather than restating them.
4. Require end-to-end completion inside the owned boundary, including controlled callers, docs, validation, and local task-branch commit for write work.
5. Require explicit blocker/bypass reporting and the final one-sentence state line when branch/worktree/commit/integration/cleanup state is reported.
6. Apply the future-consideration promotion gate; prompts cannot create scope.

## Repository-Local Workflow Requirements

- Read-only work performs no mutation, build/test, package restore, submodule setup, worktree creation, commit, integration, or cleanup.
- Write work uses the thread's exclusive WSL task worktree under `/home/operator/source/repos/worktrees`, created from current local `dev_local` through the repository helper when needed.
- Agents never contact or mutate a remote. Do not request fetch, pull, push, clone, `ls-remote`, remote APIs/CI, submodule acquisition, or indirect repository-backed package acquisition.
- Current project permissions deny shell and LSP execution and expose no custom structured execution tool. Treat executable agent work as blocked after restart; `scripts/agent-local-exec.sh` is only a separately authorized native/operator proof route. Never modify global OpenCode or host configuration.
- Do not edit the protected root, another worktree, or a local integration branch during implementation. The only protected-root mutation is guarded fast-forward closeout into `dev_local` after validation.
- A bare `push it` means local closeout into `dev_local`; it never means `git push`.
- Upstream source tasks use already-local objects, commit upstream and parent changes locally, validate offline, and retain the worktree. Changed-gitlink closeout/cleanup is blocked until canonical local retention is proven.

## Avoid

- Do not paste long plan/checklist content already stored in the repository.
- Do not create a second worktree for the same thread or share another thread's worktree.
- Do not mutate files outside this repository, global tool configuration, user profiles, caches, sibling repositories, or host policy.
- Do not leave completed write work only in a worktree; create the local task commit.
- Do not claim completion from partial implementation, skipped required proof, or unresolved blocker rows.
- Do not instruct agents to clean up before local `dev_local` containment, clean-state proof, artifact classification, and submodule retention gates pass.

## Read-Only Template

```text
Read AGENTS.md and the named current authority first.
Mode: read-only investigation/review.
Owned scope: <bounded seam>
Questions: <specific evidence questions>
Constraints:
- Do not mutate files or external state.
- Do not contact a remote.
- Do not claim coordinator completion.
Expected output: verdict, evidence, risks, blockers, next action.
```

## Write Template

```text
You own <work unit>.

Read AGENTS.md, the active plan, current decisions, and relevant code first. This prompt is procedural only.

Use the thread's assigned exclusive task worktree. Never fetch or contact a remote. Current project permissions expose no executable agent route after restart, so report command-dependent work as blocked rather than bypassing policy. Do not modify global OpenCode/host configuration or any path outside this repository.

Work the unit end to end, keep docs and the required ledger current, run the strongest honest offline validation, and commit the completed result locally. If upstream/opencode changes, retain the worktree and report changed-gitlink closeout/cleanup as blocked.

Before final reporting, reconcile the request, diff, validation, plan ledger, blockers, and Git state. End branch/worktree/commit/integration/cleanup reports with one sentence naming the current state and location.
```
