# GPT-5.6 Codex OAuth Limit Downstream Fix Plan

Date: 2026-07-10
Status: Reviewed, source-validated, and committed locally in both repositories without recording the gitlink. Publication, parent gitlink intake, artifact proof, and runtime proof remain blocked or out of scope.

## Scope

Port the temporary downstream equivalent of open upstream PR [anomalyco/opencode#36248](https://github.com/anomalyco/opencode/pull/36248) onto the pinned OpenCode `1.16.2` source at `45d95016ce5b96c172b43a531d32415015ba94dd`. Under Codex OAuth only, retain the GPT-5.5 mapping and map GPT-5.6 variants to `{ context: 500_000, input: 372_000, output: 128_000 }`. Preserve direct API-key metadata and unrelated OAuth model behavior.

The implementation lane was limited to upstream source and focused upstream tests. The current handoff lane may commit the reviewed source/test delta in the submodule and this execution record in the parent. It must not push either repository, record the local-only submodule commit in the parent gitlink, change sidecar pins, build or publish a sidecar artifact, change parent runtime/control behavior, or launch runtime/UI validation.

The delta is temporary and must be omitted or dropped when equivalent upstream behavior is already present in the target upstream lineage.

## Worktree And Branch State

- Parent worktree: `/home/operator/source/repos/worktrees/OpenCodeAvalonia-gpt56-oauth-limit`
- Parent branch: `ai/gpt56-oauth-limit`, created from freshly fetched `origin/dev` at `3cf8bf6746c68843ffa2bbfbdaf977d0180e6ff5`
- Upstream checkout: `upstream/opencode`
- Upstream branch: `avalonia/gpt56-oauth-limit`
- Upstream base and recorded parent gitlink: `45d95016ce5b96c172b43a531d32415015ba94dd`
- Local upstream commit: `1057d1e051942c572d5c329af5eeb1aa1a86ba02` (`fix(openai): use codex context limits for gpt-5.6`)
- Selected custom sidecar remains `1.16.2-avalonia.20260608.1`; this lane does not alter or rebuild it.

## Implementation Plan

1. Add the GPT-5.6 Codex OAuth-only limit mapping alongside the existing GPT-5.5 override.
2. Add focused coverage for unchanged GPT-5.4 metadata, retained GPT-5.5 limits, corrected bare/Sol/Terra/Luna GPT-5.6 limits, source-map non-mutation, and unchanged missing-auth/API-auth model maps.
3. Review the exact parent/submodule diff and leave the uncommitted source ready for independent review and validation.

## Pre-Publication And Rebase Retirement Gate

Immediately before committing or publishing this downstream delta, and again whenever rebasing or moving the parent gitlink onto a newer upstream lineage, inspect the target lineage for [anomalyco/opencode#36248](https://github.com/anomalyco/opencode/pull/36248) or equivalent GPT-5.6 OAuth limit behavior. If that lineage already maps GPT-5.6 to `{ context: 500_000, input: 372_000, output: 128_000 }` while retaining the GPT-5.5 mapping, omit or drop this temporary downstream commit instead of carrying duplicate logic. Carry the commit only while the target lineage lacks the equivalent behavior.

Retirement-gate recheck on 2026-07-10:

- Public upstream PR `anomalyco/opencode#36248` is open and unmerged at head `d17b881cb22e22f36d2676dd982cb34672b6a7b4`.
- Public `anomalyco/opencode` `dev` is `9976269ab1accfc9f9dc98a4a688c516934de422`; its current `packages/opencode/src/plugin/openai/codex.ts` retains only the GPT-5.5 OAuth override and does not contain the GPT-5.6 limit mapping.
- The parent-recorded pinned target lineage `45d95016ce5b96c172b43a531d32415015ba94dd` also lacks the GPT-5.6 mapping, as shown by the reviewed source diff from that exact base.
- Therefore the temporary downstream commit remains required for this pinned lineage. Re-run this gate before any later rebase, publication, or parent gitlink intake.

## Review And Validation Evidence

- Independent review verdict: `validated-for-next-lane`, with no current-scope findings; the exact upstream PR matcher using `model.id.includes("gpt-5.6")` is intentionally retained.
- **passed:** `bun test test/plugin/codex.test.ts` from `packages/opencode`: 16 passed, 0 failed, 33 assertions.
- **failed:** `bun typecheck` from `packages/opencode`: four unrelated diagnostics already present on the pinned base in `src/mcp/index.ts`, `src/tool/task.ts`, and `test/session/compaction.test.ts`; no diagnostic referenced either changed Codex file. This is not a typecheck pass claim.
- **passed:** parent and submodule diff/conflict hygiene; only the two reviewed upstream files and this parent plan are task-owned tracked/untracked changes before handoff, with no unresolved conflicts, staged content, secrets, or generated tracked noise found.
- Dependency bootstrap caveat: frozen install was blocked by a pre-existing stale root patch declaration. A task-local `bun install --no-save --ignore-scripts` was used; `bun.lock` and relevant package manifests remained byte-identical, while only ignored `node_modules/`/cache dependency artifacts were created. Those ignored artifacts are retained and must not be staged.
- **not run:** sidecar artifact build/release, exact-artifact runtime proof, parent pin/gitlink validation, and runtime/UI launch. No artifact or runtime behavior is claimed.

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
- [x] Verify the upstream commit remains local-only and unpublished: no existing remote-tracking branch contains it and `git ls-remote --heads origin refs/heads/avalonia/gpt56-oauth-limit` returned no ref.
- [x] Commit only this plan in the parent without staging the changed gitlink.
- [ ] Push/publish the upstream change (explicitly out of scope; no push authorized).
- [ ] Update and commit the parent gitlink (explicitly out of scope and prohibited while the upstream commit is local-only).
- [ ] Build, publish, and prove the selected custom sidecar artifact (out of scope for this lane).

## Source-To-Artifact State

| Gate | Current state | Required later action |
| --- | --- | --- |
| Upstream source | Reviewed and source-validated local commit `1057d1e051942c572d5c329af5eeb1aa1a86ba02` on `avalonia/gpt56-oauth-limit` | Preserve this exact commit for the publication lane. |
| Upstream reachability/publication | Not satisfied; `1057d1e051942c572d5c329af5eeb1aa1a86ba02` is local-only and no push is authorized | In a separately authorized publication lane, push `avalonia/gpt56-oauth-limit` to the configured fork and verify exact commit reachability. |
| Parent gitlink | Unchanged at `45d95016ce5b96c172b43a531d32415015ba94dd` | After upstream publication, record the reachable upstream commit in a parent commit. |
| Sidecar version/pin | Unchanged at `1.16.2-avalonia.20260608.1` | Build and publish the appropriate custom sidecar, update provenance/pins through a separately authorized lane, and validate the running artifact. |
| Runtime proof | Not claimed | Validate the exact supported custom sidecar artifact before claiming runtime behavior. |

## Manual Blocker And Bypass Ledger

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| Upstream publication | The submodule publish gate requires a remotely reachable upstream commit before any parent gitlink handoff | A later lane explicitly authorized to push the local upstream commit | The user explicitly prohibits all pushes in this lane, overriding the standing narrow publication authorization | Local source commit only; explicitly not accepted as publication/fetchability proof | Explicit no-push constraint | Open; blocks gitlink intake | Publish the exact local commit to `Simoyd/opencode` on `avalonia/gpt56-oauth-limit`, then verify reachability. |
| Parent gitlink | A parent commit must not point at a local-only upstream commit | A later parent integration lane after upstream reachability is proven | This lane explicitly prohibits staging or committing the changed gitlink | Parent plan commit only; gitlink stays unstaged and recorded at `45d95016ce5b96c172b43a531d32415015ba94dd` | Explicit lane constraint | Open; blocked by publication | Update and commit the gitlink only after exact upstream reachability is proven. |
| Release artifact | Supported runtime behavior requires a selected custom sidecar artifact containing the change | Sidecar build/release resources and a separately authorized artifact/pin update lane | Artifact build, release, pin changes, and publication are out of scope | Source-only implementation; not accepted as artifact or runtime proof | Explicit lane constraint | Open | Build/publish/prove the custom sidecar and update provenance/pins in the owning lane. |
| Package typecheck | A clean package-wide typecheck would strengthen handoff proof | Repair or accepted classification of the four unrelated pinned-base diagnostics | `bun typecheck` fails outside the changed Codex files; changing those diagnostics is outside this task | Focused tests passed and changed files had no reported diagnostics; no clean typecheck claim | No bypass accepted as a pass | Open, non-blocking for this reviewed local source commit | Repair/rebase away the pinned-base diagnostics in their owning scope, then rerun typecheck. |
| Dependency bootstrap | Focused validation required installed dependencies | A pinned base with a non-stale root patch declaration or later dependency-maintenance fix | Frozen install failed on the pre-existing stale patch declaration | Task-local non-frozen `bun install --no-save --ignore-scripts`; lockfile/manifests remained byte-identical and ignored dependency artifacts are retained | Narrow validation-only workaround recorded | Resolved for focused validation only | Do not stage ignored artifacts; fix the stale patch declaration separately if promoted. |
