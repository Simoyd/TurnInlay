# GPT-5.6 Codex OAuth Limit Downstream Fix Plan

Date: 2026-07-10
Status: Local merge `b49bd35920761a1d119f7e431086ef772521c75e` is complete with parents task `d524aa5140a016e7a8c43c96723145271b2adee0` then integrated source `77fa9bc6c8dadc01eb052cbf9a40d04f080c4e29`. Its tree is content-preserving relative to the accepted candidate that passed independent review, remediation, cumulative executable validation, and pre-merge evidence/docs reconciliation, so that product evidence applies to the merge. The merge preserves published source/gitlink and both pins at `737a16a012f4c08a5234e00b2d77ac1fd883fccf` and selected release identity `1.16.2-avalonia.20260608.1`. The earlier task-specific no-push restriction was honored through the accepted local handoff and was superseded on 2026-07-12 by the user's explicit bare `push` authorization. The commit containing this update is the authorized integration payload; exact push, protected-root sync/gitlink alignment, and cleanup results are reported in the external Git handoff rather than self-recorded. No release, real OAuth/provider, UI, or live Windows/managed-WSL proof is claimed, and those caveats do not block integration.

## Scope

Port the temporary downstream equivalent of open upstream PR [anomalyco/opencode#36248](https://github.com/anomalyco/opencode/pull/36248) onto the pinned OpenCode `1.16.2` source at `45d95016ce5b96c172b43a531d32415015ba94dd`, then keep the parent gitlink and source-provenance pins aligned to the current published, buildable source target `737a16a012f4c08a5234e00b2d77ac1fd883fccf`. Historical commit `1057d1e051942c572d5c329af5eeb1aa1a86ba02` introduced the reviewed behavior: under Codex OAuth only, retain the GPT-5.5 mapping and map GPT-5.6 variants to `{ context: 500_000, input: 372_000, output: 128_000 }`. Commit `737a16a012f4c08a5234e00b2d77ac1fd883fccf` preserves that behavior and repairs the frozen source build. Preserve direct API-key metadata, unrelated OAuth model behavior, and the selected release version `1.16.2-avalonia.20260608.1`.

The first source and parent integration lanes ended at parent commit `f3e5f845e13418224033b1310ad17322bf085be0`, which recorded historical behavior commit `1057d1e051942c572d5c329af5eeb1aa1a86ba02`; focused committed-gitlink/release-metadata guards and the fast suite passed against that prior parent state. The first authoritative sidecar build attempt then exposed a stale package/lock mismatch and failed during frozen install before artifact creation. The upstream repair was published as `737a16a012f4c08a5234e00b2d77ac1fd883fccf` and directly source-validated. Exact validated product/alignment commit `dd659cf844d71f2b6a37bdee602b9dc3736bf77a` subsequently recorded the repaired gitlink/pins atomically, after which the required fast and selected-binary runtime validations passed. Later task-branch commits through merge parent `d524aa5140a016e7a8c43c96723145271b2adee0` are docs-only handoff records. That historical qualification did not apply to the cumulative product/build merge content, so it received the fresh cumulative validation now anchored to `b49bd35920761a1d119f7e431086ef772521c75e`.

The delta is temporary and must be omitted or dropped when equivalent upstream behavior is already present in the target upstream lineage.

## Parent Merge Handoff

- Merge result: local merge `b49bd35920761a1d119f7e431086ef772521c75e` on `ai/gpt56-oauth-limit` records first parent `d524aa5140a016e7a8c43c96723145271b2adee0` and second parent immutable integration source `77fa9bc6c8dadc01eb052cbf9a40d04f080c4e29`. `S1/C2` is retained only as a historical review-wave label.
- Preserved task authority: recorded gitlink, runtime resolver pin, and SidecarEnsure pin remain `737a16a012f4c08a5234e00b2d77ac1fd883fccf`; selected release identity remains `1.16.2-avalonia.20260608.1`; exact prior local dev-artifact/runtime evidence remains historical evidence for `dd659cf844d71f2b6a37bdee602b9dc3736bf77a` rather than a cumulative merged-candidate claim.
- Incorporated root behavior: lock-authoritative disposable build-input normalization and provenance across native/current-RID, Windows copied-workspace, and managed WSL routes; compact checkout-isolated Windows workspace paths; runtime/package provenance enforcement; bounded sanitized SidecarEnsure output; ordinary `run-windows.cmd` logging limited to launcher stage/exit metadata in `launcher.log`; detailed text/binlogs produced only with explicit `OPENCODE_AVALONIA_ENABLE_SENSITIVE_BUILD_DIAGNOSTICS` opt-in and only for reached build/publish stages; opt-in warning, environment-log suppression, `ProjectImports=None`, ignored sensitive-log location, short retention/secret review/deletion guidance; both Windows launchers preserving literal `!` and exact nonzero exits; and one absolute exact managed-WSL distro grammar enforced before WSL by launcher PowerShell, sample-project MSBuild, SidecarEnsure tool, runtime/provisioner, and final launcher-helper boundaries.
- Completed: independent cumulative review, remediation, the complete executable validation route in `docs/playbooks/test-selection.md`, the pre-merge post-validation documentation gate below, and local content-preserving merge `b49bd35920761a1d119f7e431086ef772521c75e`. The commit containing this update is the authorized integration payload. The allowed closeout route is to push task `HEAD` to `origin/dev` without publishing `ai/gpt56-oauth-limit`, then guard-fast-forward the protected root and align its recorded gitlink before dynamic-worktree/task-branch cleanup if safe. No push, root sync, cleanup, release, UI, OAuth, or live Windows/managed-WSL action is claimed by this plan update.

## Worktree And Branch State

- Parent worktree: `/home/operator/source/repos/worktrees/OpenCodeAvalonia-gpt56-oauth-limit`
- Parent branch: `ai/gpt56-oauth-limit`, created from freshly fetched `origin/dev` at `3cf8bf6746c68843ffa2bbfbdaf977d0180e6ff5`
- Upstream checkout: `upstream/opencode`
- Upstream branch: `avalonia/gpt56-oauth-limit`
- Upstream base and prior parent gitlink: `45d95016ce5b96c172b43a531d32415015ba94dd`
- Historical behavior commit: `1057d1e051942c572d5c329af5eeb1aa1a86ba02` (`fix(openai): use codex context limits for gpt-5.6`)
- Current published/buildable upstream source target: `737a16a012f4c08a5234e00b2d77ac1fd883fccf` (`fix(opencode): restore frozen Bun install`), verified reachable at `Simoyd/opencode` `refs/heads/avalonia/gpt56-oauth-limit`
- Prior atomic parent integration commit: `f3e5f845e13418224033b1310ad17322bf085be0`; exact validated product/alignment commit `dd659cf844d71f2b6a37bdee602b9dc3736bf77a` atomically records gitlink/source pins at `737a16a012f4c08a5234e00b2d77ac1fd883fccf`. The docs-only qualification for later task commits ends at pre-merge tip `d524aa5140a016e7a8c43c96723145271b2adee0`.
- Closeout state: `b49bd35920761a1d119f7e431086ef772521c75e` content-preservingly records the accepted candidate. The branch intentionally remained local and unpushed through the prior handoff, when `origin/dev` was `77fa9bc6c8dadc01eb052cbf9a40d04f080c4e29` and no remote task ref existed. The user's explicit bare `push` authorization on 2026-07-12 superseded that local-only terminal state. The commit containing this update is the authorized integration payload; exact remote and cleanup outcomes remain external Git handoff facts.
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

### Pre-Commit Cumulative Candidate Chronology

- **initial build failed, candidate unchanged:** the exact solution build could not find the already installed Bun `1.3.14` because it was absent from `PATH`; this was an environment-path blocker, not a source failure.
- **retry progressed, then deterministic failure:** with Bun on `PATH`, solution build passed; boundary tests passed 119/119; SidecarEnsure passed 323 with 1 Windows-only skip; and the forced exact-selected-source build passed. The fast suite then failed one deterministic message-contract test after 1,985 passes and 1 skip. `Risk=RuntimeSidecar` was not run against that failing candidate.
- **remediation:** the message-contract defect was corrected without changing the selected sidecar source/gitlink or release identity.
- **final full `-t:Rebuild`:** `passed`, 0 warnings/errors, 33.02s.
- **exact prior failing message-contract test:** `passed`, 1/1, 4.37s.
- **boundary tests:** `passed`, 119/119, 14.49s.
- **SidecarEnsure:** `passed`, 323 passed, 1 Windows-only skip, 16.22s.
- **forced exact-selected-source build:** `passed`, 24.67s; frozen install and normalization used exact source/gitlink `737a16a012f4c08a5234e00b2d77ac1fd883fccf`, source-lock SHA-256 `25047d9bbbe2ec453af514f25e7df00cd9b505e0d97bcbc5b006265c969722aa`, and plan fingerprint `21eefd4b3257ed0300b0e64f5d3aea02d2b7dda9a858599fb91eca0477511ac1`.
- **fast suite:** `passed`, 1,986 passed, 1 skipped, 0 failed, 180.54s.
- **`Risk=RuntimeSidecar`:** `passed`, 52/52, 54.30s.
- **artifact/provenance:** `1.16.2-avalonia.dev`, `linux-x64`, identity hash `C8C579D37CB168C2561D5E00A900E9A304B78FA968FDE2A77A37AB6DA1760183`, executable SHA-256 `16f3df688069b0ad3c4daf430f0c96cd74a1a32edc39e5f35027b1bd9e6ee760`, size `150370432`, mode `0755`.
- **final hygiene:** 0 task processes; clean submodule; no unstaged or unmerged paths; gitlink, resolver pin, SidecarEnsure source pin, and release identity aligned.
- **proof boundary:** local dev-artifact/runtime proof only. Release/OAuth/provider/UI/live Windows/managed-WSL proof remains unclaimed. Product tests were not rerun after the subsequent docs-only evidence edits and are `not applicable` to that docs-only mutation.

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
5. The historical final evidence lane changed only those three docs and its evidence candidate passed its docs-only precommit checks through merge parent `d524aa5140a016e7a8c43c96723145271b2adee0`. That historical no-rerun classification did not apply to the product/build/runtime merge candidate, so the fresh cumulative route recorded above was required and passed before the local merge commit.

## Mandatory Post-Validation Documentation Gate

This gate occurs after the complete executable route and before the local merge commit. It cannot be collapsed into the executable-validation step or deferred until after commit.

1. Record every exact validation result, including command status, counts/timings when available, and any failed, timed-out, blocked, not-run, or not-applicable proof.
2. Reconcile residual blockers and narrower proof boundaries in `docs/architecture/current-state.md`, this active plan, applicable wording in `docs/decisions/2026-05-03-repo-sidecar-version-lock-policy.md`, `plans/2026-07-11-frozen-sidecar-lock-drift-plan.md`, `plans/README.md` routing, and `docs/playbooks/test-selection.md`. Update other evidence wording only when the executable results make it applicable.
3. Keep exact merge-parent provenance as `HEAD` `d524aa5140a016e7a8c43c96723145271b2adee0` and `MERGE_HEAD` `77fa9bc6c8dadc01eb052cbf9a40d04f080c4e29`; do not invent or pre-record the future merge commit SHA.
4. Rerun docs-only diff/conflict/stale-wording/ledger-shape/path-scope hygiene against the reconciled files and restage all corrections.
5. Permit the local merge commit only after the executable evidence and this documentation gate are both accepted. This gate passed before `b49bd35920761a1d119f7e431086ef772521c75e`; the then-active no-push restriction was honored and was later superseded by the 2026-07-12 bare `push` authorization.

## Mandatory Post-Merge Documentation Reconciliation

After local merge `b49bd35920761a1d119f7e431086ef772521c75e`, the six-doc reconciliation was prepared and staged without pushing. Its historical pre-commit checklist was:

1. Record exact merge SHA `b49bd35920761a1d119f7e431086ef772521c75e`, its ordered parents, accepted cumulative evidence, residual blockers, and the local/unpushed restriction in the six owned surfaces.
2. Retire or historicalize transient candidate mechanics from current-state, the durable decision, plan routing, and test-selection; keep detailed chronology in this dated plan and the frozen plan.
3. State durably that the reconciliation payload is committed as a local docs-only descendant of `b49bd35920761a1d119f7e431086ef772521c75e`, with its exact tip reported in Git handoff rather than self-recorded.
4. Rerun docs-only diff/conflict/stale-wording/merge-pending/test-route/ledger/path-scope/agreement hygiene and stage only the six reconciliation docs.
5. Commit the docs-only payload without pushing, then verify final tracked state is clean, the branch remains local/unpushed, and no remote integration occurred.

The commit containing this update is the required local docs-only descendant of b49bd35920761a1d119f7e431086ef772521c75e. Its exact SHA and post-commit clean/local/unpushed verification are intentionally reported in the Git handoff rather than self-recorded.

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
- [x] Merge immutable protected-root commit `77fa9bc6c8dadc01eb052cbf9a40d04f080c4e29` with `--no-ff --no-commit`, resolve the current-state conflict, preserve the GPT-5.6 operational pins, and classify old-pin test fixtures as explicitly synthetic.
- [x] Stage the complete cumulative merge candidate for independent review without committing or pushing.
- [x] Reconcile current-state, decisions, playbooks, both active plans, and plan routing with the pre-commit cumulative merge behavior and stage the docs remediation.
- [x] Complete independent cumulative review of the staged parent merge candidate.
- [x] Remediate the accepted deterministic message-contract finding without changing selected source/pins/release identity.
- [x] Run the authorized cumulative build/test/runtime validation against the reviewed and remediated merge candidate, including the exact prior failure rerun and final full route.
- [x] After executable validation, record exact results and residual blockers in current-state, this plan, applicable decision/evidence wording, the frozen plan, plan routing, and test-selection; rerun docs hygiene/stale scans and restage.
- [x] Create local merge `b49bd35920761a1d119f7e431086ef772521c75e` with parents `d524aa5140a016e7a8c43c96723145271b2adee0` then `77fa9bc6c8dadc01eb052cbf9a40d04f080c4e29` after review, validation, and post-validation documentation acceptance; no push occurred.
- [x] Reconcile the six owned docs with the exact merge SHA/parents, accepted evidence, residual blockers, local/unpushed restriction, and historicalized candidate mechanics; run docs hygiene and stage exactly those six docs for a local docs-only descendant commit without self-recording its future SHA.
- [x] Classify exact descendant SHA and post-commit clean/local/unpushed verification as external Git handoff obligations rather than durable pending checkboxes. The commit containing this update is the required local docs-only descendant of b49bd35920761a1d119f7e431086ef772521c75e. Its exact SHA and post-commit clean/local/unpushed verification are intentionally reported in the Git handoff rather than self-recorded.
- [x] Record that the 2026-07-12 bare `push` authorization supersedes the task-specific no-push restriction and authorizes normal closeout through `origin/dev` without publishing `ai/gpt56-oauth-limit`.
- [x] Classify exact push, protected-root fast-forward/gitlink alignment, and dynamic-worktree/task-branch cleanup results as external Git handoff facts; do not claim them prospectively in this payload.

## Source-To-Artifact State

| Gate | Current state | Required later action |
| --- | --- | --- |
| Upstream source | Published/buildable commit `737a16a012f4c08a5234e00b2d77ac1fd883fccf` on `avalonia/gpt56-oauth-limit`; it contains historical behavior commit `1057d1e051942c572d5c329af5eeb1aa1a86ba02` plus the frozen-install/Ghostty repair. Direct frozen install, installed-patch inspection, executable build/version/help, and Codex tests 16/16 passed; package typecheck retains four unrelated pinned-base errors | Preserve this exact source lineage unless the retirement gate later applies. |
| Upstream reachability/publication | Satisfied; exact current source commit `737a16a012f4c08a5234e00b2d77ac1fd883fccf` verified reachable at `Simoyd/opencode` `refs/heads/avalonia/gpt56-oauth-limit` | No publication action remains for this commit. |
| Parent gitlink/source pins | Satisfied in local merge `b49bd35920761a1d119f7e431086ef772521c75e`: gitlink and both operational pins are `737a16a012f4c08a5234e00b2d77ac1fd883fccf`; cumulative pin/build/runtime proof applies because the merge is content-preserving. | Preserve alignment through the authorized `origin/dev` closeout and guarded root gitlink alignment. |
| Release version/artifact | Selected release identity remains `1.16.2-avalonia.20260608.1`; no release artifact built from `737a16a012f4c08a5234e00b2d77ac1fd883fccf` has been built, published, or proven; release-artifact availability is not claimed | Explicitly out of current scope; any release publication/identity work requires a separately authorized owning lane. |
| Local dev-artifact/runtime proof | Satisfied for the content now recorded by local merge `b49bd35920761a1d119f7e431086ef772521c75e`. The stamped `linux-x64` dev executable matched source `737a16a0`, identity hash `C8C579...0183`, and SHA-256 `16f3df...760`; final fast passed 1,986 with 1 skip and `Risk=RuntimeSidecar` passed 52/52 with 0 task processes. Subsequent docs-only edits do not stale this proof. | Preserve the exact evidence and source/release/platform distinction. |
| Real OAuth/provider proof | Not run; blocked and out of current scope absent credentials and provider authorization | No bypass; obtain credentials and provider authorization in a separately authorized owning lane. |
| UI proof | Not run; manual UI validation is not authorized and is out of current scope | No bypass; run only after explicit authorization in an owning lane. |

## Manual Blocker And Bypass Ledger

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| Upstream publication | The submodule publish gate requires a remotely reachable upstream commit before parent gitlink handoff | Publication authorization and exact fork reachability | Supplied by a separate authorized lane | No bypass | Publication completed | Resolved; exact commit reachable | Preserve the verified commit/ref evidence for parent commit review. |
| Prior parent integration and local validation | The six aligned paths had to move atomically; the validated product/alignment commit had to record the new gitlink/pins before authoritative local validation | Atomic prior parent commit and the two then-required validation commands | Supplied by the completed parent validation lane | No bypass | Required actions completed | Resolved only for pre-merge `dd659cf`; fast and selected-binary runtime suites passed there | Preserve as historical evidence; do not substitute it for cumulative merge proof. |
| Parent push and remote integration | The earlier task-specific no-push scope had to be honored until the user changed it | Explicit authorization for normal integration closeout | The earlier instruction prohibited remote mutation until superseded | No bypass; the work remained local through accepted validation and reconciliation | Superseded by the user's explicit bare `push` on 2026-07-12 | Authorized closeout; no push result is claimed by this docs payload | Commit this payload, push task `HEAD` to `origin/dev` without publishing `ai/gpt56-oauth-limit`, then report the exact remote result externally. |
| Release publication and selected identity | Release publication/identity claims require separately authorized release work | Release resources, identity selection, and explicit authorization | Release build, publication, identity changes, and pin changes are out of current scope | No bypass | Explicit lane constraint | Out of current scope; no release artifact built from `737a16a012f4c08a5234e00b2d77ac1fd883fccf` has been built, published, or proven; availability is not claimed | Leave release publication/identity work to a separately authorized owning lane; it does not block local dev-artifact/runtime validation. |
| Real OAuth/provider proof | A real provider claim requires credentials and provider authorization | Credentials and provider authorization | Neither is available or authorized in this lane | No bypass | No bypass accepted | Blocked and out of current scope; not run | Obtain credentials and provider authorization in a separately authorized owning lane. |
| UI validation | Operator-visible behavior requires manual UI proof when the owning lane requests it | Explicit authorization for a manual/operator UI run | Agents must not launch the app by default, and this lane prohibits UI action | No bypass | Manual route not authorized | Out of current scope; not run | Run only after explicit authorization in an owning lane. |
| Package typecheck | A clean package-wide typecheck would strengthen broader package proof | Repair or accepted classification of the four unrelated pinned-base diagnostics | `bun typecheck` fails outside the changed Codex files; changing those diagnostics is outside this task | Focused and authoritative local sidecar tests passed; no clean package-wide typecheck claim | No bypass accepted as a pass | Open caveat, not a blocker to the validated task scope | Repair/rebase away the pinned-base diagnostics in their owning scope, then rerun typecheck. |
| Dependency bootstrap | Reproducible source and sidecar builds require frozen install | Correct npmcli patch declaration and public-upstream-consistent Ghostty lock resolution | The first authoritative attempt exposed the stale source state before artifact creation | Historical non-frozen install was used only for focused behavior tests and was never accepted as artifact/runtime proof | Repair was implemented and published | Resolved; direct frozen install and parent-authoritative exact-gitlink artifact/runtime validation passed at `737a16a012f4c08a5234e00b2d77ac1fd883fccf` | Preserve the initial failure and repair chronology. |
| Local merge and docs lifecycle | Root build/diagnostics behavior and task GPT-5.6 source/pin behavior must coexist in one accepted merge with durable final-state evidence | Accurate durable wording without a self-referential payload SHA or prospective closeout result | A commit cannot record its own SHA or prove later Git operations | No bypass; final cumulative proof remains applicable to the content-preserving merge | Review, remediation, validation, pre-merge reconciliation, local merge, and authorization reconciliation completed | The commit containing this update is the authorized integration payload; exact remote integration, guarded root sync/gitlink alignment, and cleanup results remain external Git handoff facts | Execute the authorized route after committing this payload; preserve manual Windows/OAuth/UI/release caveats as separate non-blocking evidence boundaries. |
| Inherited Windows/managed-WSL exit-1 rerun | The unresolved operator route needs live Windows evidence before its functional cause can be diagnosed or claimed fixed | Operator rerun of the same UNC `run-windows.cmd` route and sanitized stderr/launcher diagnostic location | Agents may not launch this Windows/UI route without exact authorization, and this lane prohibits it | No bypass; source tests and automated WSL/Linux validation are not a live Windows pass | No manual acceptance supplied | Open manual blocker; not run | Operator reruns the route, retains sensitive opt-in logs only if needed, secret-reviews before sharing, and reports sanitized evidence. |

## Final Gap Analysis

- **Actionable cumulative sidecar scope:** Review, remediation, cumulative validation, pre-merge docs reconciliation, and local content-preserving merge `b49bd35920761a1d119f7e431086ef772521c75e` are complete. The commit containing this update is the authorized integration payload; its exact SHA and all subsequent Git closeout results are reported externally.
- **Release:** explicitly out of current scope. The selected release identity is unchanged, and no immutable release artifact or publication is claimed.
- **Real OAuth/provider:** blocked and out of current scope because credentials and provider authorization were not available; fake-provider runtime proof does not satisfy or claim this gate.
- **GUI/manual UI:** not authorized and out of current scope; no visual or operator-flow claim is made.
- **Package-wide typecheck:** four unrelated pinned-base diagnostics remain a caveat for their owning scope, not a blocker to this validated local sidecar request.
- **Bypasses and process state:** The historical task-local non-frozen install was a focused-test fallback only and was not accepted as artifact/runtime proof; final proof used the repaired frozen path, and no task-owned process remained after validation.
- **Git handoff:** local merge `b49bd35920761a1d119f7e431086ef772521c75e` has ordered parents `d524aa5140a016e7a8c43c96723145271b2adee0` and `77fa9bc6c8dadc01eb052cbf9a40d04f080c4e29`; its content-preserving tree retains the accepted product evidence. The branch's earlier intentional unpushed state is historical. The 2026-07-12 authorization permits committing this payload, pushing task `HEAD` to `origin/dev` without publishing `ai/gpt56-oauth-limit`, then guarded protected-root fast-forward/gitlink alignment and dynamic-worktree/task-branch cleanup when safe. The external Git handoff records what actually succeeds or is skipped/blocked.
