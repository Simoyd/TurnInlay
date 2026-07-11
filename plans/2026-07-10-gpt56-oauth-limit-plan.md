# GPT-5.6 Codex OAuth Limit Downstream Fix Plan

Date: 2026-07-10
Status: Upstream source is reviewed, source-validated, published, and verified reachable. Atomic parent integration commit `f3e5f845e13418224033b1310ad17322bf085be0` records the aligned gitlink and source-provenance pins; committed-gitlink guards and the six-assembly fast suite passed against that commit. Parent push is unauthorized/not run, while selected release identity/artifact work, `Risk=RuntimeSidecar`, current-RID artifact/runtime proof, real OAuth/provider proof, and manual UI proof remain open, blocked, or not run as recorded below.

## Scope

Port the temporary downstream equivalent of open upstream PR [anomalyco/opencode#36248](https://github.com/anomalyco/opencode/pull/36248) onto the pinned OpenCode `1.16.2` source at `45d95016ce5b96c172b43a531d32415015ba94dd`, then atomically align the parent gitlink and source-provenance pins to the published result `1057d1e051942c572d5c329af5eeb1aa1a86ba02`. Under Codex OAuth only, retain the GPT-5.5 mapping and map GPT-5.6 variants to `{ context: 500_000, input: 372_000, output: 128_000 }`. Preserve direct API-key metadata, unrelated OAuth model behavior, and the selected release version `1.16.2-avalonia.20260608.1`.

The source implementation lane was limited to upstream source and focused upstream tests. After a separately authorized publication lane published and verified the exact upstream commit, parent commit `f3e5f845e13418224033b1310ad17322bf085be0` atomically recorded the reachable gitlink, matching resolver/SidecarEnsure source pins, and truthful current docs. Focused committed-gitlink/release-metadata guards and the fast suite then passed against that exact commit. This work does not change the release version/tag/artifact identity, build or publish a sidecar artifact, claim runtime behavior, push the parent, run `Risk=RuntimeSidecar`, or launch runtime/UI validation.

The delta is temporary and must be omitted or dropped when equivalent upstream behavior is already present in the target upstream lineage.

## Worktree And Branch State

- Parent worktree: `/home/operator/source/repos/worktrees/OpenCodeAvalonia-gpt56-oauth-limit`
- Parent branch: `ai/gpt56-oauth-limit`, created from freshly fetched `origin/dev` at `3cf8bf6746c68843ffa2bbfbdaf977d0180e6ff5`
- Upstream checkout: `upstream/opencode`
- Upstream branch: `avalonia/gpt56-oauth-limit`
- Upstream base and prior parent gitlink: `45d95016ce5b96c172b43a531d32415015ba94dd`
- Published upstream commit and parent-HEAD recorded gitlink: `1057d1e051942c572d5c329af5eeb1aa1a86ba02` (`fix(openai): use codex context limits for gpt-5.6`), verified reachable at `Simoyd/opencode` `refs/heads/avalonia/gpt56-oauth-limit`
- Atomic parent integration commit: `f3e5f845e13418224033b1310ad17322bf085be0` (`Integrate GPT-5.6 OAuth source provenance`)
- Selected custom sidecar remains `1.16.2-avalonia.20260608.1`; it was not altered or rebuilt.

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
- **passed against parent commit `f3e5f845e13418224033b1310ad17322bf085be0`:** `git rev-parse HEAD:upstream/opencode` returned `1057d1e051942c572d5c329af5eeb1aa1a86ba02`; the resolver and SidecarEnsure source constants were also aligned to `1057d1e051942c572d5c329af5eeb1aa1a86ba02`, while selected release identity remained `1.16.2-avalonia.20260608.1`.
- **passed:** `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~CurrentRidUsesForkReleaseMetadata|FullyQualifiedName~SidecarGitlinkMatchesResolverExpectedCommit" -m:1`: 2 passed, 0 failed, 0 skipped.
- **passed, not timed out:** `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1`: 1,512 passed across six assemblies, 0 failed, 0 skipped.
- **passed:** final parent `git diff --check`, exact Markdown conflict-marker scan, and tracked `git status --short` hygiene after validation; tracked state was clean at that checkpoint.
- **passed in the docs follow-up lane:** `git diff --check`; exact `^(<<<<<<<|=======|>>>>>>>)` scan of this plan; targeted stale integration-status wording scan; and exact parent commit, committed gitlink, and release-identity checks. Changed-file review found only this plan.
- **not run:** selected artifact rebuild/publication, selected release identity update, `Risk=RuntimeSidecar`, current-RID artifact/runtime validation, real OAuth/provider proof, and manual UI validation. No artifact, runtime, provider, or UI behavior is claimed.

## Parent Integration Sequence And Result

1. Reviewed the complete six-path parent diff: `upstream/opencode`, the runtime resolver expected fork commit, the SidecarEnsure expected source commit, current truth, the version-lock decision, and this plan.
2. Created atomic parent integration commit `f3e5f845e13418224033b1310ad17322bf085be0` containing those six aligned paths.
3. Verified `HEAD:upstream/opencode` records `1057d1e051942c572d5c329af5eeb1aa1a86ba02`.
4. Ran the two focused parent guards and six-assembly fast suite against that exact parent commit; both passed without a fix commit.
5. Parent push remains unauthorized and was not run.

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
- [x] In the pre-commit integration phase, align the parent gitlink, resolver expected fork commit, and SidecarEnsure expected source commit to `1057d1e051942c572d5c329af5eeb1aa1a86ba02`.
- [x] Update current truth, the version-lock decision, and this plan without changing the release version or making artifact/runtime claims.
- [x] Review the complete six-path parent diff and create atomic parent integration commit `f3e5f845e13418224033b1310ad17322bf085be0`.
- [x] Verify committed `HEAD:upstream/opencode`, the resolver pin, and the SidecarEnsure pin all record `1057d1e051942c572d5c329af5eeb1aa1a86ba02`, with release identity unchanged at `1.16.2-avalonia.20260608.1`.
- [x] Run the two focused parent guards against the atomic commit: 2 passed, 0 failed, 0 skipped.
- [x] Run `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1` against the atomic commit: 1,512 passed across six assemblies, 0 failed, 0 skipped, not timed out.
- [x] Run final post-validation parent diff/conflict/status hygiene; passed with clean tracked state.
- [x] Reconcile this active plan with the exact post-commit validation/blocker state and pass the docs-only hygiene checks with only this plan changed.
- [ ] Push the parent integration (not authorized/not run; validation is satisfied, but explicit push authorization remains required).
- [ ] Build and publish a custom sidecar artifact from the selected source (not run; requires a separately authorized release lane).
- [ ] Update the selected release identity and corresponding pins/provenance for that artifact (not run; blocked until the owning release lane selects and publishes a new artifact identity).
- [ ] Run `Risk=RuntimeSidecar` against the rebuilt selected current-RID artifact (not run; blocked on that artifact).
- [ ] Prove the exact current-RID artifact/runtime behavior and real Codex OAuth/provider route (blocked on the new selected artifact plus credentials/provider access; not run).
- [ ] Run manual UI validation (not run; manual/operator-owned).

## Source-To-Artifact State

| Gate | Current state | Required later action |
| --- | --- | --- |
| Upstream source | Reviewed and source-validated commit `1057d1e051942c572d5c329af5eeb1aa1a86ba02` on `avalonia/gpt56-oauth-limit`; focused tests passed and package typecheck failed only on recorded unrelated pinned-base diagnostics | Preserve this exact source lineage unless the retirement gate later applies. |
| Upstream reachability/publication | Satisfied; exact commit verified reachable at `Simoyd/opencode` `refs/heads/avalonia/gpt56-oauth-limit` | No publication action remains for this commit. |
| Parent gitlink/source pins | Satisfied in `f3e5f845e13418224033b1310ad17322bf085be0`; committed gitlink and both constants align on `1057d1e051942c572d5c329af5eeb1aa1a86ba02`, and focused guards plus the fast suite passed | Preserve this atomic commit and validation evidence; push only with explicit authorization. |
| Release version/artifact | Version remains `1.16.2-avalonia.20260608.1`; no artifact from the new source was built, published, selected, or claimed | Build/publish a new artifact in a separately authorized release lane, then update the selected release identity and provenance pins in that owning scope. |
| Runtime/provider proof | `Risk=RuntimeSidecar`, exact current-RID artifact/runtime proof, and real OAuth/provider proof were not run and are not claimed | After a new selected artifact exists, run sidecar risk validation and prove the real OAuth/provider route with required credentials/access. |
| UI proof | Not run; manual/operator-owned | Run the authorized manual UI route after the selected artifact/runtime path is available. |

## Manual Blocker And Bypass Ledger

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| Upstream publication | The submodule publish gate requires a remotely reachable upstream commit before parent gitlink handoff | Publication authorization and exact fork reachability | Supplied by a separate authorized lane | No bypass | Publication completed | Resolved; exact commit reachable | Preserve the verified commit/ref evidence for parent commit review. |
| Parent integration and validation | The six aligned paths must move atomically; committed-gitlink verification must precede validation | Atomic parent commit plus focused and fast validation | Supplied by the completed parent integration/validation lane | No bypass | Commit/validation lane completed | Resolved; `f3e5f845e13418224033b1310ad17322bf085be0` passed the two focused guards and 1,512-test fast suite | Preserve exact commit/result evidence. |
| Parent push | The validated parent commits are not on `origin/dev` | Explicit push authorization | This lane explicitly prohibits push/merge | Local parent commits only; not treated as remote integration | Authorization not supplied | Open; push not run | On explicit authorization, use the repo merge-to-`origin/dev` closeout and guarded root-sync/cleanup procedure. |
| Release artifact and selected identity | Supported runtime behavior requires a newly built/published selected custom sidecar artifact containing the change | Sidecar build/release resources, release identity selection, and a separately authorized artifact/pin update lane | Artifact build, publication, identity changes, and pin changes are out of scope | Source-only integration; not accepted as artifact or runtime proof | Explicit lane constraint | Open; artifact build/publication and selected identity update not run | Build/publish the custom sidecar, select its release identity, and update provenance/pins in the owning lane. |
| Runtime and real OAuth/provider proof | Runtime claims require `Risk=RuntimeSidecar`, current-RID exact-artifact proof, and a real OAuth/provider route | New selected artifact plus credentials/provider access | No new artifact or credentials/provider route is available in this lane | No fake-server or source-only bypass is accepted as runtime/provider proof | No bypass accepted | Blocked; not run | After artifact selection, run `Risk=RuntimeSidecar` and exact current-RID runtime/OAuth/provider validation. |
| UI validation | Operator-visible behavior requires manual UI proof when the owning lane requests it | Explicitly authorized manual/operator UI run | Agents must not launch the app by default, and this lane prohibits UI action | None | Manual route retained | Open; not run/manual | Operator runs the authorized UI smoke after artifact/runtime readiness. |
| Package typecheck | A clean package-wide typecheck would strengthen handoff proof | Repair or accepted classification of the four unrelated pinned-base diagnostics | `bun typecheck` fails outside the changed Codex files; changing those diagnostics is outside this task | Focused tests passed and changed files had no reported diagnostics; no clean typecheck claim | No bypass accepted as a pass | Open, non-blocking for this reviewed local source commit | Repair/rebase away the pinned-base diagnostics in their owning scope, then rerun typecheck. |
| Dependency bootstrap | Focused validation required installed dependencies | A pinned base with a non-stale root patch declaration or later dependency-maintenance fix | Frozen install failed on the pre-existing stale patch declaration | Task-local non-frozen `bun install --no-save --ignore-scripts`; lockfile/manifests remained byte-identical and ignored dependency artifacts are retained | Narrow validation-only workaround recorded | Resolved for focused validation only | Do not stage ignored artifacts; fix the stale patch declaration separately if promoted. |
