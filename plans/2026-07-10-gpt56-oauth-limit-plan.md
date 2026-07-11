# GPT-5.6 Codex OAuth Limit Downstream Fix Plan

Date: 2026-07-10
Status: Complete for the user-requested local sidecar source, build, and runtime scope. Exact validated product/alignment commit `dd659cf844d71f2b6a37bdee602b9dc3736bf77a` atomically records published upstream source/gitlink `737a16a012f4c08a5234e00b2d77ac1fd883fccf` and its matching operational pins. Direct source proof and parent-authoritative exact-gitlink current-RID dev-artifact/runtime validation passed against that product state. Subsequent task-branch commits are docs-only handoff evidence and do not alter the validated product state. The selected release identity remains `1.16.2-avalonia.20260608.1`; no release artifact built from `737a16a012f4c08a5234e00b2d77ac1fd883fccf` has been built, published, or proven, and release-artifact availability is not claimed. Release publication/identity work is out of current scope. Real OAuth/provider proof is blocked and out of current scope absent credentials and provider authorization; manual UI validation was not authorized and is out of current scope. No bypass was accepted as completion evidence: the historical task-local non-frozen install was used only for focused behavior tests, was never accepted as artifact/runtime proof, and was superseded by passed frozen-install and exact-gitlink artifact/runtime validation. Parent push remains prohibited by the user.

## Scope

Port the temporary downstream equivalent of open upstream PR [anomalyco/opencode#36248](https://github.com/anomalyco/opencode/pull/36248) onto the pinned OpenCode `1.16.2` source at `45d95016ce5b96c172b43a531d32415015ba94dd`, then keep the parent gitlink and source-provenance pins aligned to the current published, buildable source target `737a16a012f4c08a5234e00b2d77ac1fd883fccf`. Historical commit `1057d1e051942c572d5c329af5eeb1aa1a86ba02` introduced the reviewed behavior: under Codex OAuth only, retain the GPT-5.5 mapping and map GPT-5.6 variants to `{ context: 500_000, input: 372_000, output: 128_000 }`. Commit `737a16a012f4c08a5234e00b2d77ac1fd883fccf` preserves that behavior and repairs the frozen source build. Preserve direct API-key metadata, unrelated OAuth model behavior, and the selected release version `1.16.2-avalonia.20260608.1`.

The first source and parent integration lanes ended at parent commit `f3e5f845e13418224033b1310ad17322bf085be0`, which recorded historical behavior commit `1057d1e051942c572d5c329af5eeb1aa1a86ba02`; focused committed-gitlink/release-metadata guards and the fast suite passed against that prior parent state. The first authoritative sidecar build attempt then exposed a stale package/lock mismatch and failed during frozen install before artifact creation. The upstream repair was published as `737a16a012f4c08a5234e00b2d77ac1fd883fccf` and directly source-validated. Exact validated product/alignment commit `dd659cf844d71f2b6a37bdee602b9dc3736bf77a` subsequently recorded the repaired gitlink/pins atomically, after which the required fast and selected-binary runtime validations passed. Subsequent evidence and correction commits on the task branch are docs-only handoff records; they do not alter the validated product state or rerun product/runtime validation, push, remotely integrate, publish a release, launch UI, perform OAuth actions, or clean up.

The delta is temporary and must be omitted or dropped when equivalent upstream behavior is already present in the target upstream lineage.

## Worktree And Branch State

- Parent worktree: `/home/operator/source/repos/worktrees/OpenCodeAvalonia-gpt56-oauth-limit`
- Parent branch: `ai/gpt56-oauth-limit`, created from freshly fetched `origin/dev` at `3cf8bf6746c68843ffa2bbfbdaf977d0180e6ff5`
- Upstream checkout: `upstream/opencode`
- Upstream branch: `avalonia/gpt56-oauth-limit`
- Upstream base and prior parent gitlink: `45d95016ce5b96c172b43a531d32415015ba94dd`
- Historical behavior commit: `1057d1e051942c572d5c329af5eeb1aa1a86ba02` (`fix(openai): use codex context limits for gpt-5.6`)
- Current published/buildable upstream source target: `737a16a012f4c08a5234e00b2d77ac1fd883fccf` (`fix(opencode): restore frozen Bun install`), verified reachable at `Simoyd/opencode` `refs/heads/avalonia/gpt56-oauth-limit`
- Prior atomic parent integration commit: `f3e5f845e13418224033b1310ad17322bf085be0`; exact validated product/alignment commit `dd659cf844d71f2b6a37bdee602b9dc3736bf77a` atomically records gitlink/source pins at `737a16a012f4c08a5234e00b2d77ac1fd883fccf`. Subsequent task-branch commits are docs-only handoff evidence and do not alter that validated product state.
- Parent handoff: task work is locally committed on `ai/gpt56-oauth-limit`, tracked state is clean at handoff, the branch is intentionally unpushed, and no remote integration occurred.
- Selected release identity remains `1.16.2-avalonia.20260608.1`; no release artifact built from `737a16a012f4c08a5234e00b2d77ac1fd883fccf` has been built, published, or proven, and release-artifact availability is not claimed.

## Source And Provenance Pin Work

1. Add the GPT-5.6 Codex OAuth-only limit mapping alongside the existing GPT-5.5 override and focused coverage.
2. Publish the exact reviewed source commit and verify it is reachable from the approved fork branch.
3. Align the parent gitlink, runtime resolver expected fork commit, SidecarEnsure expected source commit, current truth, decision note, and this plan on that exact published commit.

## Out-Of-Scope Release Publication And Identity Work

The selected release identity remains `1.16.2-avalonia.20260608.1`. No release artifact built from `737a16a012f4c08a5234e00b2d77ac1fd883fccf` has been built, published, or proven; release-artifact availability is not claimed. Building or publishing a release artifact, changing any release version/tag/artifact identity, and proving release-grade behavior are explicitly out of current scope and are not prerequisites for the local current-RID dev-artifact/runtime validation recorded below.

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
- **failed before artifact creation:** the first authoritative parent sidecar build stopped during frozen install because `package.json` still declared the npmcli agent patch for `4.0.0` while the lock selected `4.0.2`; the stale Ghostty lock source also required a public-upstream-consistent resolution. No sidecar artifact or runtime proof resulted from this attempt.
- **repaired and published:** upstream commit `737a16a012f4c08a5234e00b2d77ac1fd883fccf` retargets the unchanged npmcli agent patch to `4.0.2` and refreshes the Ghostty lock entry to the public upstream `513463a` resolution.
- **passed directly at `737a16a012f4c08a5234e00b2d77ac1fd883fccf`:** frozen install; inspection that the installed npmcli patch applied; executable build with ignored outputs under `packages/opencode/dist/`; executable `--version` and `--help`; and the Codex suite with 16 passed, 0 failed. These are source/build proofs, not parent SidecarEnsure, selected release artifact, or runtime proofs.
- **passed in the source handoff lane:** parent and submodule diff/conflict hygiene found only the two reviewed upstream files and this parent plan as task-owned changes before that handoff, with no unresolved conflicts, staged content, secrets, or generated tracked noise.
- Historical dependency bootstrap caveat: before the repair, focused behavior validation used a task-local non-frozen install because the stale patch declaration blocked frozen install. Commit `737a16a012f4c08a5234e00b2d77ac1fd883fccf` now repairs that source defect, and direct frozen install passed. Ignored dependency/build artifacts remain untracked and must not be staged.
- **passed against parent commit `f3e5f845e13418224033b1310ad17322bf085be0`:** `git rev-parse HEAD:upstream/opencode` returned `1057d1e051942c572d5c329af5eeb1aa1a86ba02`; the resolver and SidecarEnsure source constants were also aligned to `1057d1e051942c572d5c329af5eeb1aa1a86ba02`, while selected release identity remained `1.16.2-avalonia.20260608.1`.
- **passed against that prior `1057d1e0` parent state:** `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~CurrentRidUsesForkReleaseMetadata|FullyQualifiedName~SidecarGitlinkMatchesResolverExpectedCommit" -m:1`: 2 passed, 0 failed, 0 skipped.
- **passed against that prior `1057d1e0` parent state, not timed out:** `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1`: 1,512 passed across six assemblies, 0 failed, 0 skipped.
- **passed at that prior checkpoint:** final parent `git diff --check`, exact Markdown conflict-marker scan, and tracked `git status --short` hygiene; tracked state was clean.
- **passed in the docs follow-up lane:** `git diff --check`; exact `^(<<<<<<<|=======|>>>>>>>)` scan of this plan; targeted stale integration-status wording scan; and exact parent commit, committed gitlink, and release-identity checks. Changed-file review found only this plan.
- **passed in the historical pre-authoritative-validation lane:** parent `git diff --check`; exact conflict-marker scans of all changed text files; clean upstream status/branch/HEAD and remote-containment checks at `737a16a012f4c08a5234e00b2d77ac1fd883fccf`; stale tracked-reference audit; and parent changed-file/staging review. At that checkpoint, the parent diff was limited to the gitlink, both operational constants, current-state, the version-lock decision, and this plan, with no staged paths.
- **passed against exact validated product/alignment commit `dd659cf844d71f2b6a37bdee602b9dc3736bf77a`:** `HEAD:upstream/opencode` and both operational source pins record `737a16a012f4c08a5234e00b2d77ac1fd883fccf`.
- **passed:** `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1`: 1,512 passed, 0 failed, 0 skipped across six assemblies in 190.875 seconds.
- **passed:** `bash scripts/run-slow-tests-with-sidecar.sh --filter "Risk=RuntimeSidecar"`: 45 passed, 0 failed, 0 skipped in `OpenCodeAvalonia.Runtime.Tests`, 78.513 seconds overall; the other assemblies had no matching tests.
- **passed local current-RID artifact identity:** app-local `samples/OpenCodeAvalonia.DebugHost/bin/Debug/net10.0/runtimes/linux-x64/native/opencode` reported `1.16.2-avalonia.dev`, with source/gitlink `737a16a012f4c08a5234e00b2d77ac1fd883fccf`, SHA-256 `4766f910c153198f1b691bec12c9f373083fa02925b45b0dbf5a0c5a7f77d99d`, mode `0755`, size `150366336` bytes, and an app-local stamp recording exact source/provenance.
- **passed live selected-binary runtime proof:** fake-provider tests exercised process startup/readiness/version/authenticated health, session/event routes, session/stream/cancel/fork/follow-up, leasing/isolation, catalog/context/turn boundaries, and shutdown. No task-owned process remained. This is local dev-artifact/runtime proof, not real OAuth, GUI, immutable release-artifact, or release-publication proof.
- **out of current scope:** release publication/identity work. No release artifact built from `737a16a012f4c08a5234e00b2d77ac1fd883fccf` has been built, published, or proven, and release-artifact availability is not claimed.
- **blocked and out of current scope:** real OAuth/provider proof, absent credentials and provider authorization.
- **not authorized and out of current scope:** manual UI validation.
- No bypasses were used or proposed for artifact/runtime, release, provider, or UI proof.

## Prior Parent Integration Evidence

1. Reviewed the complete six-path parent diff: `upstream/opencode`, the runtime resolver expected fork commit, the SidecarEnsure expected source commit, current truth, the version-lock decision, and this plan.
2. Created atomic parent integration commit `f3e5f845e13418224033b1310ad17322bf085be0` containing those six aligned paths.
3. Verified `HEAD:upstream/opencode` records `1057d1e051942c572d5c329af5eeb1aa1a86ba02`.
4. Ran the two focused parent guards and six-assembly fast suite against that exact parent commit; both passed without a fix commit.
5. Parent push remains unauthorized and was not run.

## Final Authoritative Local Validation State

1. The upstream source is published at `737a16a012f4c08a5234e00b2d77ac1fd883fccf` on `avalonia/gpt56-oauth-limit`, and exact validated product/alignment commit `dd659cf844d71f2b6a37bdee602b9dc3736bf77a` records that exact gitlink and matching operational pins.
2. The initial frozen-install failure remains part of the chronology; it produced no artifact. The published repair then passed direct frozen source validation and exact-gitlink parent-authoritative local artifact/runtime validation.
3. The fast suite and `Risk=RuntimeSidecar` suite passed with the exact counts/timings above, the app-local artifact and stamp identify the exact dev source, and no task-owned process remained.
4. Current-state, this plan, and the version-lock decision now distinguish complete local dev-artifact/runtime proof from unproven real OAuth/provider, GUI, and immutable release behavior.
5. The final evidence lane changed only those three docs and its evidence candidate passed the final docs-only precommit checks before being recorded as docs-only handoff evidence. It did not perform product/runtime validation reruns, push, remote integration, release, UI, OAuth, or cleanup actions. Product/runtime reruns are not applicable after docs-only commits.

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
- [x] Record the initial authoritative sidecar build failure at frozen install before artifact creation.
- [x] Repair the stale npmcli patch declaration and Ghostty lock resolution consistently with public upstream.
- [x] Publish upstream repair commit `737a16a012f4c08a5234e00b2d77ac1fd883fccf` and verify remote reachability.
- [x] Directly validate frozen install, installed patch application, executable build/version/help, and Codex tests 16/16 at the repair commit.
- [x] Initially align the parent working-tree gitlink, resolver pin, SidecarEnsure pin, current truth, version-lock decision, and this plan to `737a16a012f4c08a5234e00b2d77ac1fd883fccf` without staging or committing; a later lane recorded the atomic parent commit before validation.
- [x] Preserve `1057d1e051942c572d5c329af5eeb1aa1a86ba02` only where it identifies the historical behavior commit or prior validation state.
- [x] Pass parent diff/conflict-marker hygiene, stale operational-reference audit, upstream clean/publication recheck, and changed-file/staging review without build or runtime actions.
- [x] Honor the user restriction not to push the parent branch; no parent push was run.
- [x] At the pre-validation checkpoint, correct release-artifact wording and distinguish the then-pending, release-independent local dev-artifact/runtime validation from out-of-scope release, provider, and UI work without changing the six-path source alignment.
- [x] Commit the repaired atomic parent gitlink/source-pin alignment as exact validated product/alignment commit `dd659cf844d71f2b6a37bdee602b9dc3736bf77a` before authoritative validation.
- [x] Run `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1`: 1,512 passed, 0 failed/skipped across six assemblies in 190.875 seconds.
- [x] Run `bash scripts/run-slow-tests-with-sidecar.sh --filter "Risk=RuntimeSidecar"`: 45 passed, 0 failed/skipped in Runtime.Tests in 78.513 seconds overall; other assemblies had no matching tests.
- [x] Record exact app-local dev artifact identity, source/provenance stamp, hash, mode, size, live route/event coverage, and clean process hygiene.
- [x] Reconcile `docs/architecture/current-state.md`, this plan, and `docs/decisions/2026-05-03-repo-sidecar-version-lock-policy.md`; pass the final docs-only precommit checks for the evidence candidate; and record it as docs-only handoff evidence without product/runtime reruns.
- [x] Classify release build/publication/identity work as explicitly out of current scope without claiming release-artifact availability.
- [x] Classify real Codex OAuth/provider proof as blocked and out of current scope absent credentials and provider authorization.
- [x] Classify manual UI validation as not authorized and out of current scope.
- [x] Preserve the parent no-push requirement; no parent push was run or authorized.

## Source-To-Artifact State

| Gate | Current state | Required later action |
| --- | --- | --- |
| Upstream source | Published/buildable commit `737a16a012f4c08a5234e00b2d77ac1fd883fccf` on `avalonia/gpt56-oauth-limit`; it contains historical behavior commit `1057d1e051942c572d5c329af5eeb1aa1a86ba02` plus the frozen-install/Ghostty repair. Direct frozen install, installed-patch inspection, executable build/version/help, and Codex tests 16/16 passed; package typecheck retains four unrelated pinned-base errors | Preserve this exact source lineage unless the retirement gate later applies. |
| Upstream reachability/publication | Satisfied; exact current source commit `737a16a012f4c08a5234e00b2d77ac1fd883fccf` verified reachable at `Simoyd/opencode` `refs/heads/avalonia/gpt56-oauth-limit` | No publication action remains for this commit. |
| Parent gitlink/source pins | Satisfied at exact validated product/alignment commit `dd659cf844d71f2b6a37bdee602b9dc3736bf77a`; gitlink and both operational pins record `737a16a012f4c08a5234e00b2d77ac1fd883fccf`. Subsequent task-branch commits are docs-only handoff evidence and do not alter that validated product state. | Preserve the atomic alignment. Do not push under the current user restriction. |
| Release version/artifact | Selected release identity remains `1.16.2-avalonia.20260608.1`; no release artifact built from `737a16a012f4c08a5234e00b2d77ac1fd883fccf` has been built, published, or proven; release-artifact availability is not claimed | Explicitly out of current scope; any release publication/identity work requires a separately authorized owning lane. |
| Local dev-artifact/runtime proof | Satisfied for exact parent/source lineage. After the historical pre-artifact frozen-install failure was repaired, the app-local stamped `linux-x64` dev executable matched source `737a16a0`, SHA-256 `4766f910c153198f1b691bec12c9f373083fa02925b45b0dbf5a0c5a7f77d99d`; fast tests passed 1,512/1,512 and `Risk=RuntimeSidecar` passed 45/45 with live selected-binary fake-provider route/event/process proof and no remaining task-owned process | No actionable local sidecar validation gap remains for this request. Preserve the exact evidence and source/release distinction. |
| Real OAuth/provider proof | Not run; blocked and out of current scope absent credentials and provider authorization | No bypass; obtain credentials and provider authorization in a separately authorized owning lane. |
| UI proof | Not run; manual UI validation is not authorized and is out of current scope | No bypass; run only after explicit authorization in an owning lane. |

## Manual Blocker And Bypass Ledger

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| Upstream publication | The submodule publish gate requires a remotely reachable upstream commit before parent gitlink handoff | Publication authorization and exact fork reachability | Supplied by a separate authorized lane | No bypass | Publication completed | Resolved; exact commit reachable | Preserve the verified commit/ref evidence for parent commit review. |
| Parent integration and local validation | The six aligned paths had to move atomically; the validated product/alignment commit had to record the new gitlink/pins before authoritative local validation | Atomic parent commit and the two required validation commands | Supplied by the completed parent validation lane | No bypass | Required actions completed | Resolved at exact validated product/alignment commit `dd659cf844d71f2b6a37bdee602b9dc3736bf77a`; fast and selected-binary runtime suites passed | Preserve the evidence in the three authority/plan docs; product/runtime reruns are not applicable after docs-only commits. |
| Parent push | The parent branch must not be pushed | Continued compliance with the explicit user restriction | Push/merge is prohibited in this task | Task work is locally committed with clean tracked state at handoff; branch intentionally unpushed; no remote integration | User explicitly said do not push parent branch | Closed for this lane; push not run | Do not push unless a later explicit instruction changes the restriction. |
| Release publication and selected identity | Release publication/identity claims require separately authorized release work | Release resources, identity selection, and explicit authorization | Release build, publication, identity changes, and pin changes are out of current scope | No bypass | Explicit lane constraint | Out of current scope; no release artifact built from `737a16a012f4c08a5234e00b2d77ac1fd883fccf` has been built, published, or proven; availability is not claimed | Leave release publication/identity work to a separately authorized owning lane; it does not block local dev-artifact/runtime validation. |
| Real OAuth/provider proof | A real provider claim requires credentials and provider authorization | Credentials and provider authorization | Neither is available or authorized in this lane | No bypass | No bypass accepted | Blocked and out of current scope; not run | Obtain credentials and provider authorization in a separately authorized owning lane. |
| UI validation | Operator-visible behavior requires manual UI proof when the owning lane requests it | Explicit authorization for a manual/operator UI run | Agents must not launch the app by default, and this lane prohibits UI action | No bypass | Manual route not authorized | Out of current scope; not run | Run only after explicit authorization in an owning lane. |
| Package typecheck | A clean package-wide typecheck would strengthen broader package proof | Repair or accepted classification of the four unrelated pinned-base diagnostics | `bun typecheck` fails outside the changed Codex files; changing those diagnostics is outside this task | Focused and authoritative local sidecar tests passed; no clean package-wide typecheck claim | No bypass accepted as a pass | Open caveat, not a blocker to the validated task scope | Repair/rebase away the pinned-base diagnostics in their owning scope, then rerun typecheck. |
| Dependency bootstrap | Reproducible source and sidecar builds require frozen install | Correct npmcli patch declaration and public-upstream-consistent Ghostty lock resolution | The first authoritative attempt exposed the stale source state before artifact creation | Historical non-frozen install was used only for focused behavior tests and was never accepted as artifact/runtime proof | Repair was implemented and published | Resolved; direct frozen install and parent-authoritative exact-gitlink artifact/runtime validation passed at `737a16a012f4c08a5234e00b2d77ac1fd883fccf` | Preserve the initial failure and repair chronology. |

## Final Gap Analysis

- **Actionable local sidecar scope:** no remaining gap. Published source, committed parent gitlink/pins, reproducible dev artifact identity/provenance, fast tests, live selected-binary runtime routes/events, shutdown, and process hygiene all have recorded evidence.
- **Release:** explicitly out of current scope. The selected release identity is unchanged, and no immutable release artifact or publication is claimed.
- **Real OAuth/provider:** blocked and out of current scope because credentials and provider authorization were not available; fake-provider runtime proof does not satisfy or claim this gate.
- **GUI/manual UI:** not authorized and out of current scope; no visual or operator-flow claim is made.
- **Package-wide typecheck:** four unrelated pinned-base diagnostics remain a caveat for their owning scope, not a blocker to this validated local sidecar request.
- **Bypasses and process state:** The historical task-local non-frozen install was a focused-test fallback only and was not accepted as artifact/runtime proof; final proof used the repaired frozen path, and no task-owned process remained after validation.
- **Git handoff:** task work is locally committed on `ai/gpt56-oauth-limit`, tracked state is clean at handoff, the branch is intentionally unpushed, and no remote integration occurred. Exact validated product/alignment commit `dd659cf844d71f2b6a37bdee602b9dc3736bf77a` remains the product/runtime validation target; subsequent task-branch commits are docs-only handoff evidence and do not alter that validated product state.
