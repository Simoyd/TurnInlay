# Upstream Submodule Local Completion And Publication Workflow

Date: 2026-04-28
Status: Accepted; local-completion boundary clarified 2026-07-20; source/QA phase and evidence-location clarification 2026-11-01

Correction note, 2026-08-23: ordinary agents integrate upstream changes into permanent filesystem `local` before parent `dev_local`; bare `push it` performs those two local integrations and no Internet mutation. Upstream task branches follow the current upstream repository's short hyphenated no-slash naming rule. The remote-publication procedure below is retained for a later separately authorized human/operator route, not ordinary local closeout or cleanup.

## Quick Rule
Commit upstream work on a short hyphenated task branch, record the gitlink in a local parent candidate, complete proof, then on authorized local closeout advance permanent upstream `dev_local` before parent `dev_local`. Initialized submodules keep manual GitHub `origin` plus guarded filesystem `local`. Later human publication is upstream first, outgoing-gitlink verification second, and parent publication last.


## Historical Publication Decision
When OpenCodeAvalonia work requires source changes in the `upstream/opencode` submodule, the retained assigned worktree may contain a local parent validation commit whose gitlink is still local-only. This is the committed provenance SidecarEnsure requires and is not a remote handoff.

A later separately authorized human/operator Internet-publication request may publish the exact clean historical task-scoped branch needed for outgoing gitlink fetchability. Bare `push it` no longer authorizes this remote route; it selects the current upstream-local then parent-local closeout.

This is the clean push boundary:

- do not push during implementation/testing merely to unlock local validation
- during authorized closeout, push the exact upstream OpenCode submodule task branch to `Simoyd/opencode` before the parent update
- do not push the OpenCodeAvalonia parent task branch unless explicitly requested
- do not merge either repo's default/integration branch unless explicitly requested
- do not use alternate remote handoff mechanisms such as bundles, vendored patches, subtree, monorepo copy, release-artifact-first, or hidden custom refs

This workflow exists because a parent repo gitlink records only a submodule commit SHA. If that SHA exists only in one agent's local submodule checkout, another worktree cannot reliably fetch it. Pushing the submodule commit to a normal branch on the configured fork makes the SHA available without merging the upstream work into the fork's main/default branch.

## Operating Principle
The submodule boundary is a normal implementation boundary, not a permission barrier.

Agents should proceed with upstream OpenCode work when the task requires a runtime seam, server route, event, capability snapshot, command resolver, compose resolver, tool descriptor, or other generic OpenCode-side hook. The expected path is to initialize `upstream/opencode` in the assigned parent task worktree, make the smallest additive upstream change, commit it on a local task branch, commit the parent gitlink and integration changes locally, validate from that exact parent candidate, and defer publication to authorized closeout.

Direct build/QA must continue past the upstream commit and complete the whole controlled unit: aligned parent pins/gitlink, all required parent code and callers, contracts, tests, owning docs/task evidence, current-RID sidecar proof or fail-closed posture, final local validation, and the local parent handoff commit. A missing push instruction, publication credentials, publication network access, or remote reachability is not a local implementation failure and must not cause the worker to stop, wait, or report `Blocked`/`Incomplete`.

For an explicitly coordinated source pass, `AGENTS.md` owns phase readiness: supply the substantial upstream-plus-parent foundation and required candidate commits, then transfer ordinary finishing defects and unrun proof as required QA starting issues. An upstream-only commit is still insufficient. Final runtime/artifact acceptance and authorized closeout still require the complete local proof below; source readiness does not satisfy them. Use owning docs for actual evidence, or an existing plan when the active role may maintain it; no new formal plan is required merely for upstream work.

During local implementation, agents should stop only for a concrete local process failure or unsafe state that prevents the next local step. Publication credentials and remote state become relevant only after authorized closeout begins. When a real failure occurs, the output must make the failed phase and boundary obvious enough to improve this process. Do not report a vague submodule blocker.

## Mental Model
There are two separate Git repositories involved:

- parent repo: `OpenCodeAvalonia`
- submodule repo: `upstream/opencode`, configured to fetch from `https://github.com/Simoyd/opencode.git`

There are also two separate durable commits:

- upstream submodule commit: the OpenCode source change
- parent OpenCodeAvalonia commit: the updated gitlink plus C# runtime/control changes, phase-owned tests/docs, and required provenance/evidence

The parent candidate is incomplete if only the submodule source changed. While its gitlink remains local-only, the assigned worktree must be retained and the candidate must not be represented as remotely recoverable. Runtime-consuming source changes are not supported merely because source exists; the custom sidecar artifact must contain the change or the feature must be capability-gated/fail-closed.

Once the complete requested parent implementation, proof, validation, and local commits exist, the local handoff is complete even though remote closeout is not requested. `Local-only` describes recoverability/publication state; it does not describe implementation completeness.

## Historical Operator Publication Scope
Agents are authorized to push an upstream submodule branch only when all of these are true:

- The user has authorized merge-to-dev or issued bare `push it`, or explicitly requested that exact upstream publication.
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

- top level is the assigned `<task-worktree>`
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

7. Record the upstream commit in a local parent candidate before final build/test.

```powershell
git add upstream/opencode <aligned-parent-files>
git commit -m "<parent candidate message>"
```

SidecarEnsure reads `HEAD:upstream/opencode`, not the parent index. The local parent candidate is therefore required for exact-gitlink provenance. Remote publication is not required for this commit or for local validation. Keep the assigned worktree and local upstream branch intact while the gitlink is unpublished.

8. If OpenCodeAvalonia runtime code depends on the upstream change, build or refresh the current-RID custom sidecar from that exact local parent commit.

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

9. Implement and commit the remaining parent OpenCodeAvalonia changes.

Examples:

- C# runtime client for the new route/event
- normalized Core contracts
- control projection changes
- capability detection or route-missing fail-closed behavior
- fake-server tests
- live custom sidecar smoke or `Risk=RuntimeSidecar` coverage when a runtime route is claimed
- docs/plan source-vs-artifact matrix

10. Run final local validation before any publication.

Validation failure must not leave a newly published upstream branch. Fix and rerun locally, or report the local candidate and exact failure while retaining the worktree.

This sequence is mandatory for final direct-build/QA acceptance. Do not replace the complete upstream-plus-parent foundation with an early upstream-only handoff after step 6, and do not wait for publication to perform local work. A coordinated source transfer follows the phase clarification above; QA completes the outstanding proof before final acceptance.

11. A local-only handoff must report all relevant pieces.

Include:

- local upstream branch name and whether it is published
- upstream commit hash
- parent OpenCodeAvalonia task branch
- parent OpenCodeAvalonia commit hash
- sidecar artifact proof state
- validation run
- whether the parent branch remains local or authorized closeout was requested

12. During authorized closeout, publish/verify upstream before the parent update.

The closeout owner must enumerate every distinct `upstream/opencode` gitlink in the outgoing parent history. If any are not reachable from approved `origin/avalonia/...` refs, publish the exact final local task branch only when all unpublished gitlinks are ancestors of that final commit. Classify the remote branch as absent, equal, behind, already-ahead-containing, or diverged; create/fast-forward/no-op as appropriate and block on divergence without force. Verify all outgoing gitlinks after publication, then push the parent tip to `origin/dev`.

Both upstream and parent publication require exactly one effective fetch URL and one effective push URL equal to their pinned repositories. Multiple or rewritten push destinations, mirror mode, and follow-tags mode block before mutation. Pushes explicitly disable mirror/follow-tags behavior and name only the intended branch refspec. Every outgoing gitlink, whether already published or local-only, must be an ancestor of the final selected gitlink; final submodule removal is outside this automatic route and fails closed.

Before the parent fast-forward, protected-root sync must initialize the root submodule when needed, then explicitly fetch and verify the changed target gitlink from an approved task branch. It aligns with `--no-fetch` only after the parent update. This avoids depending on another worktree's object store or a late implicit fetch.

Before deinitializing or removing the task-worktree submodule, cleanup clears a workflow-owned proof namespace, explicitly fetches all configured-fork heads there, and proves that every local upstream branch tip is reachable from that fresh namespace. Configured or stale `origin/*` refs are not proof. Any unrecoverable branch blocks cleanup and preserves the assigned worktree; closeout must report that blocker rather than discard or implicitly publish unrelated local source. Cleanup also blocks before removal when the protected root is not clean on ancestor local `dev`, and post-cleanup verification never repairs a wrong-branch root.

## Failure Reporting Contract
Use `Blocked` or `Incomplete` only for the phase that actually failed. During local implementation, deferred publication is not a failure. During authorized closeout, a concrete publication/reachability failure blocks only remote closeout and does not retroactively make the committed local implementation incomplete.

When a local implementation step or authorized publication step fails, use this flat ledger:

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
- Do not ask for or perform an upstream push merely to run local build/test; make the local parent candidate instead.
- Do not stop at an upstream-only commit. Coordinated source supplies the complete parent foundation and candidate; direct build/QA finishes docs/tests, required sidecar proof, final validation, and the local parent handoff commit.
- Do not report missing push authority, credentials, network access, or remote reachability as a local implementation blocker. Before authorized closeout those conditions are simply not applicable.
- Treat generic unpublished-gitlink commit prohibitions as remote handoff/integration guards in this repo. They do not prohibit the retained local parent validation or handoff commits required by this decision.
- After explicit closeout authorization, do not stop to ask again before the safe task-scoped `Simoyd/opencode` publication this decision requires.
- Do not replace a needed upstream route/event/capability seam with fragile parent-side scraping only to avoid a submodule commit.
- Do retain the assigned worktree and report the unpublished state when a local handoff contains a local-only gitlink.
- Do not call remote closeout complete until every outgoing upstream commit is reachable or publication failure is reported with the failure ledger above.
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

If no approved remote task branch contains an outgoing gitlink, authorized closeout automatically publishes the exact safe final task branch and re-runs reachability checks. If the push is rejected, credentials are unavailable, branch identity is ambiguous, the remote branch diverged, or the upstream content is unsafe, stop before the parent push and report `Blocked`.

## Artifact Intake Gate Still Applies
Pushing the upstream submodule branch only solves source commit reachability. It does not prove runtime support.

When OpenCodeAvalonia product/runtime/control code calls or advertises a new upstream route/event/behavior, one of these must be true:

- a supported custom sidecar artifact containing the upstream commit is built/proven and documented
- the current-RID app-local custom sidecar produced by the one-step dev workflow is explicitly the support claim for this slice and is live-validated
- the feature is capability-gated and fails closed on sidecars that do not expose the route/event/behavior

Do not hardcode support for a new upstream seam merely because the source submodule has the code.

## Common Failure Modes
- Parent local candidate is mistaken for a remotely recoverable handoff while its gitlink remains local-only.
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

For final local acceptance, stop and report `Blocked` only when a concrete local condition prevents safe completion. A coordinated source handoff reports pending QA as such rather than claiming these final checks passed:

- upstream source commit contains secrets, unrelated edits, generated junk, or questionable artifacts
- runtime-consuming source change has no sidecar proof and no capability-gated fail-closed behavior
- required local validation fails and cannot be fixed in scope
- parent worktree has unrelated user changes that make a safe local commit impossible
- the assigned submodule/worktree is unsafe, unavailable, or cannot record the required local commits

During authorized remote closeout, the following additional conditions block publication or parent integration:

- submodule remote is not the configured `Simoyd/opencode` fork and the correct target is unclear
- upstream branch push requires credentials or network access that are unavailable
- push would require force, branch deletion, tag push, release creation, or protected branch update
- parent gitlink commit is not reachable from the configured submodule remote before merge-to-dev and the guarded publication route cannot make it reachable

None of the closeout-only conditions above authorizes an implementation-phase stop before the complete local handoff exists.

## Explicitly Rejected Alternatives
Do not use these as normal handoff mechanisms:

- Local-only submodule commits as remote handoff: they are valid only for retained assigned-worktree validation and are not fetchable by other worktrees or CI until authorized closeout publishes them.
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
Implemented <feature>. The upstream OpenCode source change is committed at <upstream-sha> on `<upstream-branch>` with publication state `<local-only / pushed and verified>`. The parent OpenCodeAvalonia gitlink and adapter/docs/tests are committed on branch `<parent-branch>` at `<parent-sha>`. Sidecar proof: <current-RID app-local custom proof / override proof / fail-closed only / blocked>. Validation: <commands and results>. Parent closeout state: <local-only retained worktree / pushed to origin/dev with root-sync and cleanup result>.
```

Use this shape for blocked upstream submodule work:

```text
Blocked: <reason>. Upstream source state: <none/local commit/pushed branch>. Parent state: <uncommitted/committed branch and SHA>. Sidecar proof: <not run/failed/unavailable>. Required next step: <specific authorization or fix>.
```
