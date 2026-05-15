# Upstream Submodule Task-Branch Publication Workflow

Date: 2026-04-28

## Quick Rule
If an OpenCodeAvalonia task needs an upstream OpenCode source change, make and commit that change inside this thread's assigned `upstream/opencode` submodule checkout, push only a safe task-scoped `avalonia/...` branch to `Simoyd/opencode` for gitlink fetchability, then commit the parent repo gitlink plus docs/plan notes locally. Do not push the parent task branch or merge any default branch unless the user explicitly authorizes the normal parent-repo flow.

## Decision
When OpenCodeAvalonia work requires source changes in the `upstream/opencode` submodule, agents may push a task-scoped branch from that submodule checkout to the configured `Simoyd/opencode` fork solely so the parent OpenCodeAvalonia gitlink is fetchable by other worktrees, fresh clones, and CI.

This is a standing authorization for the narrow upstream submodule publication step. Agents do not need to ask again before pushing a safe, task-scoped `avalonia/...` submodule branch to `Simoyd/opencode` for gitlink fetchability, and they should not avoid upstream OpenCode source work merely because it crosses the submodule boundary.

This is the clean push boundary:

- push the upstream OpenCode submodule task branch to `Simoyd/opencode`
- do not push the OpenCodeAvalonia parent task branch unless explicitly requested
- do not merge either repo's default/integration branch unless explicitly requested
- do not use alternate handoff mechanisms such as local-only commits, bundles, vendored patches, subtree, monorepo copy, release-artifact-first, or hidden custom refs

This workflow exists because a parent repo gitlink records only a submodule commit SHA. If that SHA exists only in one agent's local submodule checkout, another worktree cannot reliably fetch it. Pushing the submodule commit to a normal branch on the configured fork makes the SHA available without merging the upstream work into the fork's main/default branch.

## Operating Principle
The submodule boundary is a normal implementation boundary, not a permission barrier.

Agents should proceed with upstream OpenCode work when the task requires a runtime seam, server route, event, capability snapshot, command resolver, compose resolver, tool descriptor, or other generic OpenCode-side hook. The expected path is to initialize `upstream/opencode` in the assigned parent task worktree, make the smallest additive upstream change, commit it in the submodule, publish the task-scoped upstream branch for fetchability, then commit the parent gitlink and OpenCodeAvalonia integration changes locally.

Agents should stop only for concrete process failures, unsafe state, or missing credentials. When they stop, the output must make the failed boundary obvious enough to improve this process. Do not report a vague submodule blocker.

## Mental Model
There are two separate Git repositories involved:

- parent repo: `OpenCodeAvalonia`
- submodule repo: `upstream/opencode`, configured to fetch from `https://github.com/Simoyd/opencode.git`

There are also two separate durable commits:

- upstream submodule commit: the OpenCode source change
- parent OpenCodeAvalonia commit: the updated gitlink plus C# runtime/control changes, tests, docs, and plan notes

The parent commit is not complete if only the submodule source changed. The upstream source change is not safely consumable by other agents if the submodule commit is local-only. Runtime-consuming source changes are not supported merely because source exists; the custom sidecar artifact must contain the change or the feature must be capability-gated/fail-closed.

## Scope Of Authorization
Agents are authorized to push an upstream submodule branch only when all of these are true:

- The work is an OpenCodeAvalonia task being performed in the current thread's assigned OpenCodeAvalonia task worktree.
- The upstream source edit is made inside that worktree's own `upstream/opencode` checkout.
- The upstream source change has been committed locally in the submodule.
- The branch name is task-scoped and non-default, under a normal branch namespace such as `avalonia/<task-slug>`.
- The remote is the configured submodule fork remote, currently `https://github.com/Simoyd/opencode.git`.
- The push is a normal non-force branch push.
- The purpose is only to make the parent repo's recorded gitlink fetchable.
- The branch target is new or fast-forwardable and does not overwrite another agent's published work.

This authorization does not allow:

- pushing the OpenCodeAvalonia parent task branch
- treating a bare `push it` as permission to push the parent task branch
- pushing to `anomalyco/opencode`
- pushing to arbitrary personal forks or remotes not configured for the submodule
- pushing directly to upstream default/protected/integration branches such as `main`, `dev`, `latest`, or release lines
- force pushing or using `--force-with-lease`
- deleting remote branches
- pushing tags
- creating GitHub releases
- mirror pushing
- rewriting upstream remote history
- mutating external filesystem paths, caches, profile folders, sibling repos, or global Git config
- using the protected root checkout's submodule or another agent's submodule checkout
- claiming runtime support from source reachability alone

## Required Branch Naming
Use a branch name that is clearly task-scoped and unlikely to collide:

```text
avalonia/<short-task-slug>
avalonia/<yyyy-mm-dd>-<short-task-slug>
avalonia/runtime-seams/<short-task-slug>
```

Examples:

```text
avalonia/turn-boundary-seam
avalonia/2026-04-28-turn-boundary-seam
avalonia/runtime-seams/turn-boundary-v1
```

Avoid:

```text
main
dev
latest
release/*
test
fix
work
ai
tmp
```

## Required End-To-End Flow
Run this flow only from the assigned OpenCodeAvalonia task worktree, never from the protected root checkout.

Use the reusable `worktree-flow` procedure, current WSL parameters in `AGENTS.md`, and the preflight-first policy in `docs/decisions/2026-05-08-preflight-first-agent-workflow.md`. The helper script is usable for specialized upstream publication/reachability phases only when its preconditions are true for the current environment; the manual commands below are documented native equivalents for satisfying preconditions and understanding state, not a reason to bypass guards silently.

1. Verify the parent task worktree.

```powershell
git rev-parse --show-toplevel
git branch --show-current
git status --short
```

Expected state:

- top level is the assigned task worktree under `/home/operator/source/repos/worktrees`
- branch is a task branch such as `ai/<task>`
- no unrelated, unsafe, or secret changes are present

2. Initialize and verify the submodule inside that same worktree.

```powershell
git submodule update --init upstream/opencode
git submodule status -- upstream/opencode
git -C upstream/opencode status --short
git -C upstream/opencode remote -v
git -C upstream/opencode rev-parse HEAD
```

Expected state:

- `upstream/opencode` is initialized in this task worktree
- submodule working tree is clean before edits
- remote `origin` points to the configured fork, currently `https://github.com/Simoyd/opencode.git`
- the starting commit matches the parent repo gitlink unless intentionally updating from another reachable upstream commit

3. Create or reuse the task-scoped branch in the submodule.

```powershell
git -C upstream/opencode switch -c avalonia/<task-slug>
```

Submodules often start detached. That is normal. Create a named branch before committing so the commit has a clear publication ref. If the branch already exists locally for the same task, switch to it and verify it points at the expected work before continuing. If the remote branch already exists and is not the same task lineage, stop and report a branch-collision process failure instead of force-pushing.

4. Make upstream OpenCode source changes in `upstream/opencode` only.

Allowed examples:

- add `GET /session/{sessionID}/turns`
- add `session.turn.started`, `session.turn.updated`, or `session.turn.completed` events
- add source tests for the new OpenCode route/event
- update generated API/schema files if the upstream repo requires them for the route

Do not make parent OpenCodeAvalonia source changes inside the submodule. Do not write outside the task worktree.

5. Validate the upstream source change as appropriate.

Use the upstream repo's current test/build commands derived from its own files. If upstream validation cannot be run, record the blocker honestly in the parent plan/final response.

Validation failure is not a reason to abandon the submodule workflow. Treat it like any other implementation failure: fix it when feasible, or commit/report the best safe incomplete state with the failing command, exit state, and next required repair.

6. Commit the upstream source change inside the submodule.

```powershell
git -C upstream/opencode status --short
git -C upstream/opencode add <upstream-files>
git -C upstream/opencode commit -m "<upstream message>"
git -C upstream/opencode rev-parse HEAD
```

Do not commit generated artifacts, secrets, unrelated edits, or local caches unless they are required upstream source artifacts and intentionally reviewed.

7. Push the submodule task branch to `Simoyd/opencode` for fetchability.

```powershell
git -C upstream/opencode push -u origin HEAD:refs/heads/avalonia/<task-slug>
```

This is the only routine push allowed by this decision. It publishes the upstream source commit so the parent gitlink can be fetched elsewhere. It does not publish the parent OpenCodeAvalonia task branch.

If this push fails for credentials, remote policy, network, branch collision, or hook reasons, report it as a process failure with the exact command, remote URL, branch name, local upstream commit, and error text. Do not rewrite the solution to avoid the upstream change unless the user explicitly changes the product direction.

8. Verify the exact upstream commit is reachable from the configured submodule remote.

```powershell
$upstreamCommit = git -C upstream/opencode rev-parse HEAD
git -C upstream/opencode fetch origin avalonia/<task-slug>
git -C upstream/opencode merge-base --is-ancestor $upstreamCommit origin/avalonia/<task-slug>
git -C upstream/opencode branch -r --contains $upstreamCommit
```

The parent repo must not be merged to `origin/dev` with a gitlink pointing at an upstream commit that is not reachable from `Simoyd/opencode`.

9. If OpenCodeAvalonia runtime code depends on the upstream change, build or refresh the current-RID custom sidecar from that exact upstream commit.

For the local/dev implementation path, current-RID app-local custom sidecar proof is sufficient. Published multi-RID release artifacts are not required unless the task explicitly claims downstream release support.

Use the repo-supported one-step dev workflow or its script:

```powershell
dotnet run --project samples/OpenCodeAvalonia.DebugHost
```

or, when a non-interactive validation path is needed and supported by the current repo state:

```powershell
scripts/ensure-opencode-dev-sidecar.ps1
```

The sidecar proof must establish that the running custom sidecar contains the upstream commit and exposes the new route/event/behavior. Source tests and fake-server .NET tests are not enough for runtime availability claims.

10. Implement parent OpenCodeAvalonia changes.

Examples:

- C# runtime client for the new route/event
- normalized Core contracts
- control projection changes
- capability detection or route-missing fail-closed behavior
- fake-server tests
- live custom sidecar smoke or `Risk=RuntimeSidecar` coverage when a runtime route is claimed
- docs/plan source-vs-artifact matrix

11. Commit the parent repo gitlink and related changes locally.

```powershell
git status --short
git add upstream/opencode <parent-files>
git commit -m "<parent message>"
```

The parent commit must include the changed `upstream/opencode` gitlink. If the parent source depends on the upstream change, the parent commit must also include tests/docs/plan notes explaining the source-vs-artifact state.

12. Final local handoff must report all relevant pieces.

Include:

- upstream branch name pushed to `Simoyd/opencode`
- upstream commit hash
- parent OpenCodeAvalonia task branch
- parent OpenCodeAvalonia commit hash
- sidecar artifact proof state
- validation run
- whether the parent branch remains local or was merged to `origin/dev`

## Failure Reporting Contract
When the submodule publication process fails, report `Blocked` or `Incomplete` with this flat ledger:

- stage: parent worktree verification, submodule init, upstream branch creation, upstream implementation, upstream validation, upstream commit, upstream push, reachability verification, sidecar artifact proof, parent integration, parent commit, or merge-to-dev gate
- exact command or operation that failed
- working directory used for the failing command
- parent branch and parent commit or dirty state
- submodule branch and submodule commit or dirty state
- configured submodule remote URL
- intended remote branch name
- whether the failed push was absent, rejected, non-fast-forward, authentication-blocked, hook-blocked, network-blocked, or not attempted
- whether the parent gitlink currently points at a reachable or local-only upstream commit
- sidecar proof state: not applicable, not attempted, passed, failed, or blocked
- next required action: credential fix, branch rename, upstream validation fix, sidecar intake fix, parent integration fix, user decision, or workflow tweak

Use this report to improve the process. Do not bury the failure under generic Git or submodule language.

## Agent Anti-Stall Rules
- Do not avoid upstream OpenCode source edits solely because they require touching `upstream/opencode`.
- Do not stop to ask for permission before the authorized task-scoped `Simoyd/opencode` branch push when this decision's conditions are met.
- Do not replace a needed upstream route/event/capability seam with fragile parent-side scraping only to avoid a submodule commit.
- Do not leave a local-only submodule commit as the handoff when the parent gitlink needs that commit.
- Do not call the task complete until the upstream commit is pushed or the publication failure is reported with the failure ledger above.
- Do keep changes additive, generic, and merge-friendly so the fork remains easy to rebase.
- Do keep the parent OpenCodeAvalonia task branch local unless the normal merge-to-`origin/dev` procedure is explicitly requested.

## Merge-To-Dev Gate
Before merging a parent OpenCodeAvalonia task branch that records a changed `upstream/opencode` gitlink to `origin/dev`, verify the gitlink commit is reachable from the configured submodule remote.

Required check:

```powershell
$gitlinkCommit = git rev-parse HEAD:upstream/opencode
git -C upstream/opencode fetch origin
git -C upstream/opencode branch -r --contains $gitlinkCommit
```

If no remote branch contains the gitlink commit, stop. Do not publish an unfetchable gitlink to `origin/dev`.

If the upstream commit is local and safe to publish, push the task-scoped submodule branch under this decision and re-run the reachability check. If the push is rejected, credentials are unavailable, the branch target is ambiguous, or the upstream content is unsafe, report `Blocked`.

## Artifact Intake Gate Still Applies
Pushing the upstream submodule branch only solves source commit reachability. It does not prove runtime support.

When OpenCodeAvalonia product/runtime/control code calls or advertises a new upstream route/event/behavior, one of these must be true:

- a supported custom sidecar artifact containing the upstream commit is built/proven and documented
- the current-RID app-local custom sidecar produced by the one-step dev workflow is explicitly the support claim for this slice and is live-validated
- the feature is capability-gated and fails closed on sidecars that do not expose the route/event/behavior

Do not hardcode support for a new upstream seam merely because the source submodule has the code.

## Common Failure Modes
- Parent commit records a local-only submodule commit; other worktrees cannot fetch it.
- Upstream branch is pushed to the wrong remote; `.gitmodules` still points to `Simoyd/opencode`.
- Upstream branch is force-pushed or deleted later; future clones may lose access after garbage collection.
- Parent runtime code claims support for a route that only exists in source, not in the built sidecar.
- Agent pushes the parent OpenCodeAvalonia task branch when only submodule fetchability was authorized.
- Agent pushes to `anomalyco/opencode` or a protected/default branch.
- Agent uses the protected root checkout's submodule instead of the task worktree's submodule.
- Agent mutates external caches or global configuration to make sidecar proof work.
- Agent commits upstream source but forgets to commit the parent gitlink.
- Agent commits the parent gitlink but forgets to document the upstream branch/commit and artifact state.

## Block Conditions
Stop and report `Blocked` when any of these occur:

- submodule remote is not the configured `Simoyd/opencode` fork and the correct target is unclear
- upstream branch push requires credentials that are unavailable
- push would require force, branch deletion, tag push, release creation, or protected branch update
- upstream source commit contains secrets, unrelated edits, generated junk, or questionable artifacts
- parent gitlink commit is not reachable from the configured submodule remote before merge-to-dev
- runtime-consuming source change has no sidecar proof and no capability-gated fail-closed behavior
- required validation fails and cannot be fixed in scope
- parent worktree has unrelated user changes that would make a safe commit impossible

## Explicitly Rejected Alternatives
Do not use these as normal handoff mechanisms:

- Local-only submodule commits: not fetchable by other worktrees or CI.
- Pushing the OpenCodeAvalonia parent task branch: does not make the submodule commit fetchable.
- Bundle or patch handoff: useful only for emergency/manual transfer, not clean for gitlinks.
- Vendored patch files: duplicate source truth and still require an apply step.
- Hidden custom refs: normal submodule fetches may not discover them without refspec changes.
- Subtree or monorepo copy: breaks the clean upstream boundary and bloats parent history.
- Dev-source-only without parent gitlink: acceptable for throwaway experiments only, not durable handoff.
- Release artifact first: useful for release readiness, but not a substitute for a reachable source commit and parent gitlink.

## Clean Rule
Before an OpenCodeAvalonia parent commit with a changed `upstream/opencode` gitlink is merged to `origin/dev`, the exact submodule commit must be reachable from `https://github.com/Simoyd/opencode.git` through a normal non-default branch, preferably under `refs/heads/avalonia/...`.

If OpenCodeAvalonia runtime behavior depends on that upstream commit, the current-RID custom sidecar built from that commit must also be validated through the supported resolver path, or the feature must remain capability-gated/fail-closed.

## Final Response Template
Use this shape for completed upstream submodule work:

```text
Implemented <feature>. The upstream OpenCode source change is committed at <upstream-sha> and pushed for fetchability on `Simoyd/opencode` branch `<upstream-branch>`. The parent OpenCodeAvalonia gitlink and adapter/docs/tests are committed on branch `<parent-branch>` at `<parent-sha>`. Sidecar proof: <current-RID app-local custom proof / override proof / fail-closed only / blocked>. Validation: <commands and results>. The parent branch has not been pushed or merged unless explicitly stated.
```

Use this shape for blocked upstream submodule work:

```text
Blocked: <reason>. Upstream source state: <none/local commit/pushed branch>. Parent state: <uncommitted/committed branch and SHA>. Sidecar proof: <not run/failed/unavailable>. Required next step: <specific authorization or fix>.
```
