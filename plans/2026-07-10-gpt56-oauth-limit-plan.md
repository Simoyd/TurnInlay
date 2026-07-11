# GPT-5.6 Codex OAuth Limit Downstream Fix Plan

Date: 2026-07-10
Status: Upstream source is reviewed, source-validated, published, and verified reachable. The parent gitlink and both source-provenance pins are aligned in the uncommitted parent worktree. The atomic parent integration commit must precede committed-gitlink verification and parent validation; parent commit/validation/push, release artifact work, and runtime proof remain not run or blocked.

## Scope

Port the temporary downstream equivalent of open upstream PR [anomalyco/opencode#36248](https://github.com/anomalyco/opencode/pull/36248) onto the pinned OpenCode `1.16.2` source at `45d95016ce5b96c172b43a531d32415015ba94dd`, then atomically align the parent gitlink and source-provenance pins to the published result `1057d1e051942c572d5c329af5eeb1aa1a86ba02`. Under Codex OAuth only, retain the GPT-5.5 mapping and map GPT-5.6 variants to `{ context: 500_000, input: 372_000, output: 128_000 }`. Preserve direct API-key metadata, unrelated OAuth model behavior, and the selected release version `1.16.2-avalonia.20260608.1`.

The source implementation lane was limited to upstream source and focused upstream tests. After a separately authorized publication lane published and verified the exact upstream commit, this parent integration lane records only the reachable gitlink, matching resolver/SidecarEnsure source pins, and truthful current docs. It does not change the release version/tag/artifact identity, build or publish a sidecar artifact, claim runtime behavior, run validation, commit, push, or launch runtime/UI validation. The next parent lane must commit the six aligned paths before validation because the provenance guard and SidecarEnsure read `HEAD:upstream/opencode`, not the uncommitted worktree gitlink.

The delta is temporary and must be omitted or dropped when equivalent upstream behavior is already present in the target upstream lineage.

## Worktree And Branch State

- Parent worktree: `/home/operator/source/repos/worktrees/OpenCodeAvalonia-gpt56-oauth-limit`
- Parent branch: `ai/gpt56-oauth-limit`, created from freshly fetched `origin/dev` at `3cf8bf6746c68843ffa2bbfbdaf977d0180e6ff5`
- Upstream checkout: `upstream/opencode`
- Upstream branch: `avalonia/gpt56-oauth-limit`
- Upstream base and parent-HEAD recorded gitlink: `45d95016ce5b96c172b43a531d32415015ba94dd`
- Published upstream commit and current parent-worktree gitlink: `1057d1e051942c572d5c329af5eeb1aa1a86ba02` (`fix(openai): use codex context limits for gpt-5.6`), verified reachable at `Simoyd/opencode` `refs/heads/avalonia/gpt56-oauth-limit`
- Selected custom sidecar remains `1.16.2-avalonia.20260608.1`; this lane does not alter or rebuild it.

## Source And Provenance Pin Work

1. Add the GPT-5.6 Codex OAuth-only limit mapping alongside the existing GPT-5.5 override and focused coverage.
2. Publish the exact reviewed source commit and verify it is reachable from the approved fork branch.
3. Align the parent gitlink, runtime resolver expected fork commit, SidecarEnsure expected source commit, current truth, decision note, and this plan on that exact published commit.

## Deferred Release-Version And Artifact Work

The selected release version remains `1.16.2-avalonia.20260608.1`. Building or publishing a release artifact from `1057d1e051942c572d5c329af5eeb1aa1a86ba02`, changing any release version/tag/artifact identity, and proving current-RID/runtime behavior are separate later work and are not implied by this source/provenance integration.

## Pre-Publication And Rebase Retirement Gate

Immediately before committing or publishing this downstream delta, and again whenever rebasing or moving the parent gitlink onto a newer upstream lineage, inspect the target lineage for [anomalyco/opencode#36248](https://github.com/anomalyco/opencode/pull/36248) or equivalent GPT-5.6 OAuth limit behavior. If that lineage already maps GPT-5.6 to `{ context: 500_000, input: 372_000, output: 128_000 }` while retaining the GPT-5.5 mapping, omit or drop this temporary downstream commit instead of carrying duplicate logic. Carry the commit only while the target lineage lacks the equivalent behavior.

Retirement-gate recheck on 2026-07-10:

- Public upstream PR `anomalyco/opencode#36248` is open and unmerged at head `d17b881cb22e22f36d2676dd982cb34672b6a7b4`.
- Public `anomalyco/opencode` `dev` is `9976269ab1accfc9f9dc98a4a688c516934de422`; its current `packages/opencode/src/plugin/openai/codex.ts` retains only the GPT-5.5 OAuth override and does not contain the GPT-5.6 limit mapping.
- The parent-recorded pinned target lineage `45d95016ce5b96c172b43a531d32415015ba94dd` also lacks the GPT-5.6 mapping, as shown by the reviewed source diff from that exact base.
- Therefore the temporary downstream commit remains required for this pinned lineage. It was published unchanged at `1057d1e051942c572d5c329af5eeb1aa1a86ba02`; re-run this gate before any later rebase or lineage move.

## Review And Validation Evidence

- Independent review verdict: `validated-for-next-lane`, with no current-scope findings; the exact upstream PR matcher using `model.id.includes("gpt-5.6")` is intentionally retained.
- **passed:** `bun test test/plugin/codex.test.ts` from `packages/opencode`: 16 passed, 0 failed, 33 assertions.
- **failed:** `bun typecheck` from `packages/opencode`: four unrelated diagnostics already present on the pinned base in `src/mcp/index.ts`, `src/tool/task.ts`, and `test/session/compaction.test.ts`; no diagnostic referenced either changed Codex file. This is not a typecheck pass claim.
- **passed in the source handoff lane:** parent and submodule diff/conflict hygiene found only the two reviewed upstream files and this parent plan as task-owned changes before that handoff, with no unresolved conflicts, staged content, secrets, or generated tracked noise.
- Dependency bootstrap caveat: frozen install was blocked by a pre-existing stale root patch declaration. A task-local `bun install --no-save --ignore-scripts` was used; `bun.lock` and relevant package manifests remained byte-identical, while only ignored `node_modules/`/cache dependency artifacts were created. Those ignored artifacts are retained and must not be staged.
- **not run in this parent integration lane:** parent validation, sidecar artifact build/release, exact-artifact runtime proof, and runtime/UI launch. No artifact or runtime behavior is claimed.

## Required Parent Integration Sequence

1. Review the complete six-path parent diff: `upstream/opencode`, the runtime resolver expected fork commit, the SidecarEnsure expected source commit, current truth, the version-lock decision, and this plan.
2. Create one atomic parent integration commit containing those six aligned paths.
3. Verify `HEAD:upstream/opencode` records `1057d1e051942c572d5c329af5eeb1aa1a86ba02`.
4. Run the focused provenance guards and fast suite against that exact parent commit. Do not claim validation before the committed gitlink is verified.
5. If validation fails and requires changes, fix them in a subsequent commit and validate that resulting exact commit; do not amend the atomic integration commit.
6. Do not push the parent integration unless explicitly authorized.

## Flat Done Ledger

- [x] Read parent and applicable upstream repository instructions.
- [x] Verify the protected root is `/home/operator/source/repos/OpenCodeAvalonia` on `dev` with clean short status.
- [x] Fetch `origin` and create the exclusive parent task worktree from current `origin/dev`.
- [x] Initialize only the recorded `upstream/opencode` submodule at the parent gitlink.
- [x] Create and rename the upstream-local branch to publication-compliant `avalonia/gpt56-oauth-limit` at the recorded submodule commit without losing uncommitted work.
- [x] Audit the pinned Codex model hook and existing test location.
- [x] Implement the OAuth-only GPT-5.6 mapping.
- [x] Add focused pinned-line tests for the bare and named GPT-5.6 variants, source non-mutation, and both non-OAuth paths.
- [x] Record the pre-publication/rebase retirement gate for equivalent upstream behavior.
- [x] Review changed files and pre-commit branch/status/diff/log evidence; find no secrets, conflicts, unrelated tracked changes, or generated tracked noise.
- [x] Recheck upstream PR/public `dev` and the recorded pinned target lineage; confirm the temporary commit remains needed for `45d95016ce5b96c172b43a531d32415015ba94dd`.
- [x] Run focused source validation and record the unrelated pinned-base typecheck failure without claiming a pass.
- [x] Commit the reviewed upstream source/test change locally on `avalonia/gpt56-oauth-limit` at `1057d1e051942c572d5c329af5eeb1aa1a86ba02`.
- [x] Verify the pre-publication state before handoff: the upstream commit was then local-only and unpublished.
- [x] Commit only this plan in the parent without staging the changed gitlink.
- [x] Publish upstream commit `1057d1e051942c572d5c329af5eeb1aa1a86ba02` and verify it reachable at `Simoyd/opencode` `refs/heads/avalonia/gpt56-oauth-limit`.
- [x] Align the uncommitted parent gitlink, resolver expected fork commit, and SidecarEnsure expected source commit to `1057d1e051942c572d5c329af5eeb1aa1a86ba02`.
- [x] Update current truth, the version-lock decision, and this plan without changing the release version or making artifact/runtime claims.
- [ ] Review the complete six-path parent diff, create the atomic parent integration commit, and verify `HEAD:upstream/opencode` records `1057d1e051942c572d5c329af5eeb1aa1a86ba02` (explicitly deferred by this lane).
- [ ] Run the focused provenance guards and fast suite against that exact commit; if fixes are required, add and validate a subsequent commit without amending the atomic integration commit (not run).
- [ ] Push the parent integration (not authorized/not run; blocked until the committed state is validated plus explicit push authorization).
- [ ] Build, publish, and prove the selected custom sidecar artifact (out of scope for this lane).
- [ ] Run exact-artifact runtime proof (blocked on a new artifact built from the selected source; not run).

## Source-To-Artifact State

| Gate | Current state | Required later action |
| --- | --- | --- |
| Upstream source | Reviewed and source-validated commit `1057d1e051942c572d5c329af5eeb1aa1a86ba02` on `avalonia/gpt56-oauth-limit`; focused tests passed and package typecheck failed only on recorded unrelated pinned-base diagnostics | Preserve this exact source lineage unless the retirement gate later applies. |
| Upstream reachability/publication | Satisfied; exact commit verified reachable at `Simoyd/opencode` `refs/heads/avalonia/gpt56-oauth-limit` | No publication action remains for this commit. |
| Parent gitlink/source pins | Uncommitted worktree state aligns the gitlink, resolver pin, and SidecarEnsure pin on `1057d1e051942c572d5c329af5eeb1aa1a86ba02` | Review and atomically commit the six aligned paths, verify the committed gitlink, then run focused guards and the fast suite against that exact commit; use a subsequent commit for any required fix. |
| Release version/artifact | Version remains `1.16.2-avalonia.20260608.1`; the existing release artifact identity is unchanged and no artifact from the new source is claimed | Build/publish/prove an artifact in a separately authorized release lane; change release identity only if that lane requires it. |
| Runtime proof | Not run and not claimed | Validate the exact supported custom sidecar artifact built from the selected source before claiming runtime behavior. |

## Manual Blocker And Bypass Ledger

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| Upstream publication | The submodule publish gate requires a remotely reachable upstream commit before parent gitlink handoff | Publication authorization and exact fork reachability | Supplied by a separate authorized lane | No bypass | Publication completed | Resolved; exact commit reachable | Preserve the verified commit/ref evidence for parent commit review. |
| Parent integration | The six aligned paths must move atomically; committed-gitlink verification must precede validation, and validation must precede any authorized push | A later commit/validation lane and explicit authorization before parent push | This lane explicitly prohibits validation, commit, and push | Uncommitted atomic source/provenance integration only | Explicit lane constraint | Open; integration applied but not committed or validated | Review the exact six-path diff, create the atomic commit, verify `HEAD:upstream/opencode`, run focused guards and the fast suite against that commit, add a subsequent fix commit without amending if required, and push only when explicitly authorized. |
| Release artifact | Supported runtime behavior requires a selected custom sidecar artifact containing the change | Sidecar build/release resources and a separately authorized artifact/pin update lane | Artifact build, release, pin changes, and publication are out of scope | Source-only implementation; not accepted as artifact or runtime proof | Explicit lane constraint | Open | Build/publish/prove the custom sidecar and update provenance/pins in the owning lane. |
| Package typecheck | A clean package-wide typecheck would strengthen handoff proof | Repair or accepted classification of the four unrelated pinned-base diagnostics | `bun typecheck` fails outside the changed Codex files; changing those diagnostics is outside this task | Focused tests passed and changed files had no reported diagnostics; no clean typecheck claim | No bypass accepted as a pass | Open, non-blocking for this reviewed local source commit | Repair/rebase away the pinned-base diagnostics in their owning scope, then rerun typecheck. |
| Dependency bootstrap | Focused validation required installed dependencies | A pinned base with a non-stale root patch declaration or later dependency-maintenance fix | Frozen install failed on the pre-existing stale patch declaration | Task-local non-frozen `bun install --no-save --ignore-scripts`; lockfile/manifests remained byte-identical and ignored dependency artifacts are retained | Narrow validation-only workaround recorded | Resolved for focused validation only | Do not stage ignored artifacts; fix the stale patch declaration separately if promoted. |
