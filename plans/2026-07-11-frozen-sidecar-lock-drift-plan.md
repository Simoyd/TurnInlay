# Lock-Authoritative Sidecar Build Plan

## Status

- Phase: historical source branch landed in `origin/dev` at `77fa9bc6c8dadc01eb052cbf9a40d04f080c4e29`; local merge `b49bd35920761a1d119f7e431086ef772521c75e` on `ai/gpt56-oauth-limit` records parents `d524aa5140a016e7a8c43c96723145271b2adee0` then `77fa9bc6c8dadc01eb052cbf9a40d04f080c4e29`; cumulative review, remediation, validation, pre-merge docs reconciliation, and the content-preserving merge are complete. The earlier no-push restriction was honored and was superseded by the user's explicit bare `push` authorization on 2026-07-12. The commit containing this update is the authorized integration payload; exact closeout results are reported in the external Git handoff rather than self-recorded.
- Last updated: 2026-07-12
- Current confidence: the cumulative content now recorded by `b49bd35920761a1d119f7e431086ef772521c75e` passed full rebuild, exact prior failure, boundary, 323-plus-1-skip SidecarEnsure, forced exact-source, 1,986-plus-1-skip fast, and 52-test `Risk=RuntimeSidecar` validation. This supersedes the earlier path-fix-only 1/1 scope for acceptance while preserving that chronology.
- Historical implementation worktree: `/home/operator/source/repos/worktrees/fix-frozen-sidecar`
- Historical implementation branch: `ai/fix-frozen-sidecar`
- Current merge worktree/branch: `/home/operator/source/repos/worktrees/OpenCodeAvalonia-gpt56-oauth-limit` on `ai/gpt56-oauth-limit`, local merge `b49bd35920761a1d119f7e431086ef772521c75e`
- Integration authority: `origin/dev`
- Implementation handoff commit: `547a96021030029cd633691eb28e146cdb082bdb` (`Make sidecar builds lock authoritative`)
- Ledger reconciliation: the commit containing this plan update is the final local ledger-reconciliation commit; no self-referential SHA is fabricated here
- Diagnostics follow-up commit: `37f949bc2b993bd1ed25a70d973e3fe47f364467` (`Improve sidecar failure diagnostics`)
- Diagnostics ledger reconciliation: the commit containing this plan update records the diagnostics SHA and final local handoff state without fabricating its own SHA
- Current integration authority: `origin/dev`. The merge is content-preserving relative to the accepted and validated candidate, so cumulative product evidence applies to it. The 2026-07-12 authorization allows the commit containing this update to be pushed as task `HEAD` to `origin/dev`; it does not authorize publishing `ai/gpt56-oauth-limit`. Exact remote state is not predicted here.
- Next actions: commit this authorized integration payload; push task `HEAD` to `origin/dev` without publishing the task branch; then perform guarded protected-root fast-forward/gitlink alignment and dynamic-worktree/task-branch cleanup if safe. Report exact results externally. Keep the inherited operator Windows/managed-WSL exit-1 rerun open with no bypass; it does not block integration.

## Current-Status And Supersession Note

The `45d95016ce5b96c172b43a531d32415015ba94dd` selected-source baseline, original `3cf8bf6746c68843ffa2bbfbdaf977d0180e6ff5` task baseline, and Phase 0 cleanup instructions below are historical implementation evidence. Current selected source is published commit `737a16a012f4c08a5234e00b2d77ac1fd883fccf`, and the implementation/path correction landed in `origin/dev` at `77fa9bc6c8dadc01eb052cbf9a40d04f080c4e29`. Do not rerun Phase 0 or restore the historical baseline in the current merge worktree. `S1/C2` below is a historical review-wave label, not current candidate identity.

## Goal

Make historical and future selected OpenCode commits build reproducibly when their checked-in `package.json` files name mutable GitHub refs such as `#main` but their checked-in `bun.lock` records the exact resolved commit and integrity.

The build must treat the selected OpenCode `bun.lock` as authority, normalize only disposable build inputs, keep `bun install --frozen-lockfile`, leave the selected submodule checkout unchanged, and automatically follow the lock recorded by later selected OpenCode versions.

## Verified Problem (Historical Baseline)

- OpenCodeAvalonia pins OpenCode source commit `45d95016ce5b96c172b43a531d32415015ba94dd` through the parent submodule gitlink.
- That OpenCode commit uses Bun `1.3.14`.
- `upstream/opencode/packages/app/package.json` requests `ghostty-web` as `github:anomalyco/ghostty-web#main`.
- `upstream/opencode/bun.lock` records the workspace request as `#main`, but its resolved package entry records commit identifier `20bd361` and a content integrity hash.
- After the external branch advanced to `513463a`, Bun `1.3.14` rejected a cold frozen install because resolving `#main` would change the lockfile.
- A controlled diagnostic showed that a non-frozen lockfile-only install changed only the `ghostty-web` resolution from `20bd361` to `513463a`; the selected lockfile was then restored.
- The parent checkout and submodule were clean and aligned. The failure was not caused by root-workspace dirtiness, the Windows UNC warning, or the operator's Bun version.
- Existing built/deployed packages can continue working because they contain an already-built selected sidecar; the failure appears when a source-side cache miss or invalidation forces a cold dependency install.

## Decided Product And Build Policy

1. `bun.lock` is authoritative for the dependency graph used to build the selected custom sidecar.
2. A mutable Git ref in an OpenCode manifest must never be resolved from the network to choose new source during an OpenCodeAvalonia sidecar build when the lock contains an unambiguous mapped resolution and valid integrity.
3. OpenCodeAvalonia must not modify the checked-out submodule, regenerate its lockfile, disable frozen mode, or silently upgrade dependency content.
4. Normalization applies only to disposable build inputs. It changes the mutable request to the commit already selected by the lock and leaves the lock's resolved package record and integrity unchanged.
5. A later selected OpenCode version supplies its own new lock. The normalization plan and sidecar identity therefore update automatically from that lock; no Ghostty-specific maintenance commit should be required.
6. If upstream eventually pins the manifest itself, normalization is a no-op.
7. Unsupported, missing, repository-mismatched, ambiguous, or integrity-free lock evidence fails closed with a targeted error before Bun runs.
8. `run-windows.cmd` remains an operator-owned Windows UI smoke route for this task. Agent validation uses normal WSL/Linux build, test, and sidecar-aware commands and must not attempt Windows UI launch through the WSL interoperability environment.

## Scope

- A narrow lock-to-manifest normalization planner in `tools/OpenCodeAvalonia.SidecarEnsure`.
- Disposable build-input application for every cold selected-sidecar source build route currently supported:
  - native/current-RID source builds used by WSL/Linux and other current hosts;
  - Windows current-RID builds from WSL checkouts;
  - managed Ubuntu WSL tracked-source archive builds.
- Provenance/cache identity that records the original lock identity, normalization algorithm/version, selected pins, and normalized input hashes or fingerprint.
- Focused source tests, route integration tests, real Bun cold-build proof, fast tests, and `Risk=RuntimeSidecar` proof.
- Current-state and sidecar build/test playbook updates.
- Targeted removal of all uncommitted experimental changes currently in this branch before implementation.

## Out Of Scope

- Updating OpenCode or Ghostty source versions.
- Changing the OpenCode submodule gitlink or custom sidecar version.
- Committing a maintenance patch to the OpenCode fork.
- Disabling or relaxing `--frozen-lockfile`.
- Running a non-frozen install in product build flow.
- Rewriting the selected submodule checkout.
- General package-manager abstraction, arbitrary Git protocol support, or speculative support for unknown future Bun lock formats.
- UI changes, Avalonia diagnostics migration, provider/account work, release publication, or root-workspace mutation.
- Agent-driven Windows GUI launch as automated validation.

## Phase 0 — Historical Experimental-Branch Cleanup

This phase was completed on the historical implementation branch. It is preserved as execution evidence only and must not be applied to S1/C2.

Implementation must begin by returning this task branch to its `HEAD` baseline while preserving this plan file. Do not reuse the experimental implementation as the new baseline.

### Preflight

1. Re-read `AGENTS.md` and `worktree-flow` after compaction.
2. Verify the assigned worktree, branch, and status:
   - `/home/operator/source/repos/worktrees/fix-frozen-sidecar`
   - `ai/fix-frozen-sidecar`
   - expected task branch `HEAD`: `3cf8bf6746c68843ffa2bbfbdaf977d0180e6ff5`
   - expected parent gitlink/submodule commit: `45d95016ce5b96c172b43a531d32415015ba94dd`
3. Compare current staged/unstaged status and diff against that exact branch `HEAD`. The review-time tracked-diff fingerprint was `fb9562b572a92ce9d801f8ae242b45e59611b11b821e95328797f54a75b7bd52`; treat it as drift detection evidence, not authority over current files.
4. Confirm the only tracked experimental files are the inventory below and the only untracked task source files are the listed normalizer/test plus this plan. Confirm no staged changes exist.
5. If `HEAD`, branch, submodule, staged state, path inventory, or content differs, stop and classify it before cleanup; do not overwrite possible user work.

### Tracked Experimental Files To Restore To `HEAD`

- `docs/architecture/current-state.md`
- `docs/playbooks/agent-workflow-scripts.md`
- `docs/playbooks/test-selection.md`
- `plans/README.md`
- `tests/OpenCodeAvalonia.Runtime.Tests/SidecarEnsureManagedWslPackageTests.cs`
- `tests/OpenCodeAvalonia.Runtime.Tests/SidecarEnsureWindowsBunWorkspaceTests.cs`
- `tools/OpenCodeAvalonia.SidecarEnsure/Program.cs`

### Untracked Experimental Source Files To Remove

- `tests/OpenCodeAvalonia.Runtime.Tests/SidecarEnsureBunBuildInputNormalizerTests.cs`
- `tools/OpenCodeAvalonia.SidecarEnsure/BunBuildInputNormalizer.cs`

### Preserve

- `plans/2026-07-11-frozen-sidecar-lock-drift-plan.md`
- The clean parent-recorded `upstream/opencode` gitlink and checkout.
- Generic ignored `bin/`, `obj/`, and uncertain build/cache output unless separately classified. Never use broad `git clean`, broad cache deletion, reset, wildcard deletion, submodule mutation, or unrelated cleanup.

### Positively Identified Experimental Generated State

After rechecking ownership/stamps, remove only task artifacts that contain the discarded normalization or would defeat later cold proof:

- `artifacts/frozen-sidecar-smoke/`
- `artifacts/opencode-sidecars/dev/1.16.2-avalonia.dev/linux-x64/`
- discarded-normalization workspaces under `artifacts/opencode-sidecars/dev/build-workspaces/` identified at review as `47702AE025EA9F11`, `64F77CBD5B9EB630`, and `A4FF9A32D27F4B42`
- the DebugHost app-local Linux sidecar and stamp produced by the discarded implementation
- `artifacts/opencode-sidecars/dev/.ensure.lock` only if it still records the dead review-time PID and is not held by a live process

If identity or ownership no longer matches, preserve and report rather than delete. Do not remove global Bun caches or Windows/operator package artifacts.

### Cleanup Acceptance

- Staged and unstaged diffs are empty and `git status --short` contains exactly this untracked plan before fresh implementation begins.
- The plan remains readable at the same path.
- `upstream/opencode` remains clean at the parent-recorded commit.
- The protected root remains clean on `dev` and untouched.
- Only positively identified experimental generated state was removed; uncertain ignored output remains preserved.
- After cleanup, fetch/integration drift may be reviewed, but any integration of newer `origin/dev` occurs only inside the task branch and only when required by current repo workflow.

## Proposed Design

### 1. Build A Pure Normalization Plan

Create one narrow internal planner that reads original disposable-source inputs and returns data, not side effects.

For supported Bun text lockfile version `1`:

1. Parse strict UTF-8 JSONC with comments and trailing commas, while detecting duplicate security-relevant properties rather than accepting last-value-wins behavior.
2. Read concrete workspace entries from `bun.lock.workspaces`. Accept only the empty root key or safe POSIX-relative paths; reject rooted paths, backslashes, `.`/`..` segments, and containment escapes.
3. Inspect the four direct groups Bun installs by default: `dependencies`, `devDependencies`, `optionalDependencies`, and `peerDependencies`. Preserve `peerDependenciesMeta`/`optionalPeers` as metadata rather than dependency declarations.
4. Identify canonical explicit GitHub requests `github:<owner>/<repo>#<ref>`.
   - Commit-pinned requests use lowercase hexadecimal refs of 7–40 characters and are validated against their mapped package tuple before becoming no-ops.
   - Non-commit refs such as `main` or `master` are mutable candidates.
   - Implicit-default GitHub requests, noncanonical Git/GitHub syntax, catalog-indirected Git requests, arbitrary Git protocols, and future lock formats are unsupported in the first slice and fail clearly only when they are mutable direct dependencies this build would otherwise resolve.
5. Require the matching manifest declaration and lock workspace declaration to agree exactly before either normalization or pinned/no-op classification.
6. Map a workspace declaration to Bun's package tree using verified Bun `1.3.14` precedence:
   - root workspace: package key `<dependency-key>`;
   - non-root workspace: first `<workspace-name>/<dependency-key>`, then root `<dependency-key>` fallback;
   - workspace `name`, not workspace path, forms the nested package key;
   - the dependency key is an install alias and need not equal the package name encoded in the tuple.
7. Require the selected package value to use Bun's current four-item GitHub tuple: resolution descriptor, package-info object, resolved `.bun-tag`, and integrity string.
8. Require repository agreement, a 7–40 lowercase hexadecimal resolved commit, agreement between descriptor and `.bun-tag`, and a syntactically valid Bun-supported SRI (`sha1`, `sha256`, `sha384`, or `sha512` with valid digest length). Preserve the complete tuple byte-for-byte.
9. Same dependency keys in different workspaces are handled independently. If one GitHub candidate appears in multiple dependency groups within the same workspace, fail as unsupported rather than guessing group precedence.
10. Produce a canonical sorted pin descriptor containing workspace path/name, group, dependency key, selected package key, source request, and lock-selected request.
11. Produce deterministic source/normalized file hashes and one canonical plan fingerprint. Use fixed `\n` or hash canonical data so host line endings cannot change identity.
12. Return an empty deterministic plan only when all relevant declarations are proven coherent and no supported mutable request remains.

The implementation must not hard-code `ghostty-web`, `packages/app`, `main`, or commit `20bd361`; those are test fixtures and current evidence only.

### 2. Apply Only To Disposable Inputs

The selected submodule files remain byte-for-byte unchanged.

For each planned pin, update both in the disposable input:

- the matching workspace `package.json` dependency request; and
- the matching `bun.lock.workspaces` dependency request.

Use parser-derived JSON string-token spans and replace only those selected values. Do not use regex/global replacement or whole-document serialization. Require every target exactly once as a regular file/archive entry.

Do not alter:

- the lock's resolved package entry;
- the lock's integrity hash;
- the selected submodule checkout; or
- any byte outside the selected string-token spans.

After application, reparse and verify that:

- every planned declaration now uses the lock-recorded commit request;
- every resolved package entry and integrity remain the original lock values;
- every expected normalized hash/fingerprint matches;
- byte equality outside planned token spans holds; and
- the source checkout hashes remain unchanged on success and failure.

### 3. Use One Normalization Boundary Across Existing Build Routes

Do not redesign the entire SidecarEnsure workspace lifecycle unless the baseline code proves a smaller shared boundary is impossible.

- Windows current-RID: preserve baseline copied-workspace reuse, `node_modules` clearing, and one-refresh retry. Apply/verify the directory plan after an existing source-copy refresh and before frozen Bun install; include normalized-file proof in workspace-current checks. Do not replace this lifecycle with always-fresh workspaces merely to implement normalization.
- Native/current-RID: baseline currently builds directly in the selected checkout, so add the smallest ignored repo-local disposable boundary. Materialize tracked source from the exact verified parent gitlink using the existing Git-archive precedent, apply the archive/directory plan, and run Bun there. Do not introduce a general cache framework.
- Managed WSL: normalize the existing tracked Git archive before its established safe WSL-local extraction/materialized-symlink boundary, then verify before frozen Bun install. Reuse that path/symlink policy rather than adding a second archive sandbox.

Export tracked source using the exact verified parent gitlink object, not an ambient branch and not merely an unchecked `HEAD`. The checkout is still required to be tracked-clean and aligned before planning. Derive each normalization plan from the same original selected-source bytes that are materialized.

Where mutable workspace directories are shared outside a checkout, isolate them by a canonical checkout/worktree hash or equivalent exclusive lock so dynamic task worktrees cannot delete or rewrite each other's source workspace. Prove owned-root containment and reject linked/reparse-point path components before destructive refresh operations. Keep this narrow; do not redesign unrelated cache roots.

Keep current warm app-local/cache fast paths unchanged when their stamped identity is current. A cold-build fix must not force every normal launch to rebuild.

### 4. Provenance And Cache Identity

The sidecar identity must include enough information that a cache built with one normalization cannot be accepted for another:

- normalization algorithm/schema version;
- original `bun.lock` hash already present in identity;
- deterministic normalization-plan fingerprint;
- canonical sorted pin descriptors, including workspace path/name, group, dependency key, selected package key, source request, and lock-selected request;
- source and normalized hashes of every changed input; and
- source hash of every product file that implements normalization if not already covered by existing tool-source identity.

Add a dedicated normalization schema/version rather than changing unrelated runtime or package-manifest schemas unless their envelope actually becomes incompatible. Missing/old normalization fields in an artifact stamp make that artifact stale and rebuildable; malformed selected source/lock evidence is a hard pre-Bun failure.

Compute normalization identity before route wiring so app-local cache, repo cache, Windows workspace, source archive, and managed WSL workspace all derive from the same proof. Cheap warm identity parsing remains best-effort: parse failure rejects the shortcut and falls through to strict gitlink/source validation, which owns the actionable failure.

Do not print credential-bearing Git URLs. The initially supported canonical `github:` form contains no credentials.

### 5. Fail-Closed Rules

Fail before Bun when any current-scope invariant is not proven:

- unsupported lockfile version or malformed JSONC;
- unsafe/escaping workspace path;
- missing matching workspace manifest;
- manifest/lock request mismatch;
- missing, multiple, repository-mismatched, or non-commit resolution;
- missing or invalid Bun-supported SRI integrity;
- duplicate/ambiguous relevant properties;
- descriptor/`.bun-tag` mismatch;
- unexpected source hash while applying a plan;
- missing normalization target in an exported archive/workspace; or
- post-normalization verification mismatch.

When no supported mutable GitHub request exists, return a no-op plan rather than failing merely because unrelated non-Git dependency syntax exists. Already pinned canonical GitHub requests still require lock coherence. If an unsupported mutable direct Git form would otherwise be cold-resolved, fail clearly rather than imply determinism.

New diagnostics may identify validated dependency keys and safe relative workspace/file/group locations, but must not echo arbitrary malformed specifications, credential-bearing URLs, integrity values, JSON bodies, environment values, or secrets into errors/stamps.

## Test Plan

### Pure Planner And Application Tests

- Current Ghostty-shaped fixture: mutable request becomes lock-selected commit request.
- Source manifest and source lock remain unchanged.
- Lock resolved package entry and integrity remain unchanged.
- Multiple workspaces and more than one supported mutable dependency normalize deterministically.
- Root and non-root workspace package-key precedence, workspace-name nested keys, alias keys, and root fallback map to the intended tuple.
- Each supported dependency group is covered; legal same-key use across workspaces remains independent, while unsupported same-workspace cross-group ambiguity fails.
- Already commit-pinned dependency is a no-op.
- No mutable Git dependency is a no-op.
- Idempotent application to already normalized disposable inputs.
- Manifest/lock request mismatch fails.
- Missing, ambiguous, repository-mismatched, non-commit, descriptor/tag-mismatched, or invalid-SRI resolution fails.
- Unsafe workspace path and duplicate relevant property fail.
- Unsupported lockfile version and unsupported mutable Git form fail clearly.
- Fixed `\n` output or canonical fingerprinting avoids host-dependent identity drift.
- Exact byte preservation outside selected request tokens is asserted.
- A secret sentinel embedded in malformed input is absent from diagnostics and provenance.

### Build-Route Integration Tests

- Windows WSL-checkout copied workspace is normalized before the exact still-frozen Bun invocation; baseline reuse/refresh behavior and selected checkout immutability remain proven. Add the narrow test seam needed to exercise WSL Git resolution rather than relying only on `IsWindowsHostForTesting`.
- Native/current-RID disposable tracked workspace is normalized before frozen install, uses the exact gitlink object, excludes untracked/ignored sentinels, and leaves the checkout unchanged on success/failure.
- Managed WSL cold fake route carries a non-empty normalization through tracked export/extraction before the fake WSL install accepts the exact frozen arguments; emitted package assets still pass runtime-provisioner validation.
- Warm cache/app-local identity accepts only matching normalization provenance.
- A change to selected commit, integrity, source request, algorithm version, normalizer source, or normalized output invalidates prior cache/workspace evidence.
- Missing/malformed normalization evidence stops before any Bun install request.

### Regression Tests

- Existing Windows copied-workspace stale/corrupt install-state reuse, clear, one-refresh retry, and safe deletion behavior remain baseline requirements.
- Existing managed WSL archive symlink/path safeguards remain intact.
- Existing source-cleanliness and exact-parent-gitlink checks remain intact.
- Shared mutable workspace paths are isolated/locked across task worktrees, and destructive refresh rejects containment or linked-ancestor violations.

## Validation Strategy

Run from the task worktree only after implementation:

1. Focused SidecarEnsure tests:
   - `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~SidecarEnsure" -m:1`
2. Real Bun `1.3.14` forced source-workspace-cold current-RID build:
   - bypass app-local/repo binary fast paths with the executable SidecarEnsure `--force` route in `docs/playbooks/test-selection.md`;
   - materialize a fresh task-owned disposable source workspace;
   - retain a task-local or existing Bun dependency cache without deleting the global cache;
   - record that this is source-workspace cold unless a dedicated `--cache-dir` also proves dependency-cache cold;
   - prove frozen Bun actually ran, the exact selected gitlink was exported, the disposable requests use the lock-selected commit, and selected source pre/post hashes plus status are unchanged.
3. Fast suite:
   - `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1`
4. Live selected artifact/runtime proof:
   - `bash scripts/run-slow-tests-with-sidecar.sh --filter "Risk=RuntimeSidecar"`
5. Rerun any failed test by exact fully qualified name after fixing in-scope causes.
6. Source/diff checks:
   - selected submodule clean and at parent gitlink;
   - `git diff --check`;
   - conflict-marker scan;
   - targeted scans for stale workspace-reuse and launcher wording.
7. Windows/managed-WSL platform claims:
   - automated source/fake-route tests prove normalization ordering and frozen invocation;
   - actual Windows Bun/current-RID, managed Ubuntu WSL artifact/runtime, and UI proof remain manual unless the operator explicitly supplies them;
   - operator may run `run-windows.cmd` manually from a normal Windows PowerShell environment after the committed implementation is ready.
   - the agent must not probe `run-windows.cmd` through stripped WSL-launched `cmd.exe`, `powershell.exe`, `wsl.exe`, Explorer, or Windows Terminal handoffs.

Planning and review do not count as validation. Do not claim unrun Windows or managed-WSL GUI proof. The historical cumulative merge gate required solution build, focused SidecarEnsure tests, the forced exact-selected-source build, fast suite, `Risk=RuntimeSidecar`, and final hygiene/pin checks as one route; earlier branch-specific evidence did not satisfy that gate.

Before the local merge, the completed post-validation gate recorded exact results and residual blockers in `docs/architecture/current-state.md`, `plans/2026-07-10-gpt56-oauth-limit-plan.md`, applicable decision/evidence wording, this frozen plan, `plans/README.md`, and `docs/playbooks/test-selection.md`; docs diff/conflict/stale-wording/ledger-shape/path-scope checks passed and the corrections were restaged. It preserved exact parent identities `d524aa5140a016e7a8c43c96723145271b2adee0` and `77fa9bc6c8dadc01eb052cbf9a40d04f080c4e29` without predicting the merge SHA.

That accepted pre-merge reconciliation was followed by local merge `b49bd35920761a1d119f7e431086ef772521c75e` without push. This separate docs-only reconciliation records the merge SHA/parents and local/unpushed state in the same six surfaces, reruns docs hygiene, and retires or historicalizes transient candidate mechanics from current-state, durable decision/evidence wording, plan routing, and test-selection while retaining chronology in the dated plans. The commit containing this update is the required local docs-only descendant of b49bd35920761a1d119f7e431086ef772521c75e. Its exact SHA and post-commit clean/local/unpushed verification are intentionally reported in the Git handoff rather than self-recorded.

## Documentation Plan

After implementation, update only current affected truth:

- `docs/architecture/current-state.md`
- `docs/playbooks/agent-workflow-scripts.md`
- `docs/playbooks/test-selection.md`
- `plans/README.md` routing to this plan (required by current plan-index convention)
- this plan's done and blocker ledgers

Document that the lock-authoritative normalization is a build adapter for selected source reproducibility, not a dynamic dependency upgrade, OpenCode source mutation, official-sidecar fallback, or permission to weaken frozen mode.

## Acceptance Criteria

- All Phase 0 experimental tracked/untracked source changes are removed before fresh implementation, preserving only this plan.
- The fresh diff is minimal and based on original `origin/dev`/branch `HEAD` code rather than the discarded experiment.
- A cold build with the current selected OpenCode commit and Bun `1.3.14` succeeds without changing `upstream/opencode/bun.lock` or any selected source file.
- The disposable manifest and lock workspace declarations use the commit selected by the original lock.
- The original lock resolved package entry and integrity are preserved.
- Bytes outside the selected manifest/lock request tokens are preserved.
- A later fixture lock selecting a different commit produces a different normalization plan and cache identity without code changes.
- No supported build path resolves the current external branch to choose dependency source when lock evidence is sufficient.
- Frozen install remains enabled on every affected route.
- Unsupported/ambiguous evidence fails before Bun with actionable text.
- Focused tests, forced real Bun source-workspace-cold build, fast suite, and final `Risk=RuntimeSidecar` run pass at final task state.
- Windows current-RID and managed-WSL routes have explicit source-test evidence and are not mislabeled as live platform proof.
- Current docs and this ledger are accurate.
- Historical implementation was committed on `ai/fix-frozen-sidecar` and later landed in `origin/dev` at `77fa9bc6c8dadc01eb052cbf9a40d04f080c4e29`. After review, executable validation, and pre-merge docs acceptance, it was incorporated by local content-preserving merge `b49bd35920761a1d119f7e431086ef772521c75e`. The commit containing this update is the authorized integration payload under the 2026-07-12 bare `push` instruction. Exact remote integration, guarded root sync/gitlink alignment, and cleanup results remain external Git handoff facts.

## Implementation Sequence

1. Perform and verify Phase 0 targeted cleanup, preserving this plan only.
2. Re-read baseline SidecarEnsure source/tests and identify the narrowest shared disposable-input seam.
3. Add pure normalization-plan parsing and fail-closed tests.
4. Add deterministic disposable file application and post-application verification.
5. Add normalization provenance/cache identity and its invalidation tests before route wiring.
6. Wire current-RID Windows, current-RID native, and managed WSL routes one at a time with focused tests after each slice.
7. Run focused tests and a forced real source-workspace-cold Linux/current-RID build early; correct design issues before broad validation.
8. Update current docs.
9. Run final focused, fast, and live `Risk=RuntimeSidecar` validation.
10. Inspect final diff/status/submodule state, update ledgers to pre-commit readiness, and create the implementation/docs/plan commit.
11. Reconcile this plan with validation results and the implementation commit SHA, run docs-only diff checks for that ledger update, and create a final ledger-reconciliation commit so the committed plan does not claim an unrecorded commit.
12. Hand off manual Windows `run-windows.cmd` validation to the operator; do not launch it from the agent's WSL environment.

## Max-Confidence Review Ledger

- Review state: complete; five read-only `investigate`/xhigh lanes
- Architecture/minimal seam: `session-id-0303`
- Bun lock semantics: `session-id-0302`
- Security/provenance: `session-id-0301`
- Platform/validation: `session-id-0300`
- Cleanup/workflow/handoff: `session-id-0299`
- Synthesis:
  - preserve the existing Windows workspace lifecycle and managed-WSL safe extraction instead of retaining the discarded broad rewrite;
  - add one pure Bun-v1 planner, surgical token applicators, and a minimal native disposable boundary;
  - follow Bun's actual workspace-name/package-key mapping and validate the four-item GitHub tuple plus SRI;
  - compute normalization identity before route integration and distinguish stale stamps from malformed selected source;
  - perform exact targeted Phase 0 cleanup, including positively identified generated artifacts, and never launch Windows UI from the agent's WSL interoperability environment.

## Human Decisions

- None currently identified. The user has selected lock-authoritative disposable normalization rather than an OpenCode fork maintenance pin.

## Manual Blocker And Bypass Ledger

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| Windows GUI smoke | Operator-visible Windows launch behavior | Explicit operator authorization and Windows desktop run | Agents must not launch the UI route by default; current lane prohibits it | No bypass | Not authorized | `not run`; open manual checkpoint | Run only through an explicitly authorized operator checkpoint. |
| Live Windows current-RID Bun build | Live platform proof beyond source-route tests | Normal Windows environment and operator run | Current lane prohibits Windows executable validation | Automated route tests are supplemental only, not a live pass | No manual acceptance supplied | `not run`; open manual checkpoint | Run from normal Windows and record exact artifact/provenance evidence. |
| Live Windows-hosted managed Ubuntu WSL build/runtime | Live Windows/managed-WSL platform claim | Windows host, supported Ubuntu WSL distro, and operator run | Current WSL docs lane cannot supply Windows-hosted proof | Automated package/source-route tests are supplemental only | No manual acceptance supplied | `not run`; open manual checkpoint | Run the production route from Windows after authorization and record evidence. |
| Operator-reported SidecarEnsure exit-1 failure | The Windows/managed-WSL functional cause cannot be diagnosed or claimed fixed | Operator rerun of the same UNC `run-windows.cmd` route plus sanitized stderr/launcher diagnostic location | Agents may not launch the route, and source tests cannot reproduce the operator environment | No bypass; sensitive diagnostics are optional and never a substitute for the rerun | No manual acceptance supplied | `blocked`; remains open after local merge `b49bd35920761a1d119f7e431086ef772521c75e` | Rerun the same UNC route. If sensitive opt-in logs are needed, minimize retention, review for secrets before sharing, and delete after use. |
| Dependency-cache-cold Bun build | A dependency-cache-cold claim | Separately isolated, proven-empty Bun dependency cache | The historical forced run reused available dependency cache | No bypass; source-workspace-cold is the narrower recorded proof | Narrower proof only; no dependency-cache-cold acceptance | `not run`; not required for current cumulative route unless separately promoted | Continue to label `--force` proof source-workspace-cold. |
| Frozen-lockfile enforcement | Reproducible selected-source build | None; invariant must remain enforced | Not applicable | No bypass or non-frozen product fallback permitted | Locked policy | Active invariant | Keep `--frozen-lockfile --ignore-scripts` and fail closed. |
| Selected gitlink/source cleanliness/provenance | Exact selected-source identity | Preserve the clean aligned submodule and matching pins in durable evidence | The docs-only reconciliation does not mutate product or selected-source content | No bypass | Cumulative validation completed | `passed`; exact gitlink/source/pins/release identity and frozen normalization evidence aligned | Preserve this evidence and its proof boundary. |
| Cumulative validation and docs lifecycle | Accepted merged product/build content with accurate durable final-state evidence | Accurate durable wording without a self-referential payload SHA or prospective closeout result | A commit cannot record its own SHA or prove later Git operations | No bypass; final cumulative proof applies to the content-preserving merge and supersedes earlier scoped counts for acceptance | Pre-merge gates, local merge, and authorization reconciliation completed | The commit containing this update is the authorized integration payload; exact later Git results are external handoff facts | Execute normal closeout after commit while retaining the evidence boundaries. |
| Parent push/remote integration | Compliance with the earlier no-push scope until explicitly superseded | Explicit user authorization for normal closeout | Remote mutation was prohibited before the user changed scope | No bypass; no parent remote action occurred under the earlier restriction | Superseded by explicit bare `push` on 2026-07-12 | Authorized closeout; this docs payload does not claim a push result | Push task `HEAD` to `origin/dev` without publishing `ai/gpt56-oauth-limit`, then report exact results externally. |

No bypass or fallback is accepted as cumulative validation.

## Consolidated Diagnostics Remediation Ledger

- Review authority: comprehensive review `session-id-0294`; implementation lane `session-id-0295`; consolidated remediation owns IR-01 through IR-06 only.
- IR-01: `Program.Main`, `WriteTopLevelFailure`, `SanitizeDiagnosticText`, sanitized `WriteStep`, and automatic WSL/WSL-Git/distro/exact-object invocation suppression form one final safe rendering path; child streams are not forwarded raw into MSBuild output.
- IR-02: `SanitizeDiagnosticLine` combines exact `ProcessRequest` values with span replacement for quoted/relative/absolute paths, URL/Git specs, credentials/tokens, integrity/hash/base64 bodies, environment assignments, and JSON; independent theory rows prove each data class.
- IR-03: `CreateSanitizedProcessFailureDetail` ranks stderr/error lines without dropping safe text, preserves bracketed and uppercase codes, emits category/exit fallback text, and always appends the truncation marker when capture was truncated.
- IR-04: `ToolFailureException` metadata and sensitive values survive copied-workspace retry, managed-WSL transient retry, checkout-distro validation, and default-distro probing; focused tests assert final stage/category/exit code.
- IR-05: `CaptureProcessOutputAsync` uses bounded 4 KiB reads with 32 KiB per-stream/64 KiB total retention; exact-object binary stdout remains complete while exact-object stderr uses the bounded text reader.
- IR-06: ordinary `run-windows.cmd` clears timestamp state, uses `timestamp-unavailable` fallback, creates `launcher.log` before `pushd`, records only launcher stage/exit metadata there, and preserves live MSBuild console output. Detailed text/binlogs stay disabled unless `OPENCODE_AVALONIA_ENABLE_SENSITIVE_BUILD_DIAGNOSTICS` is explicitly enabled, and are produced only for reached build/publish stages; the opt-in warns about sensitive content, suppresses environment capture, uses `ProjectImports=None`, and requires short retention, secret review, and secure deletion. Both Windows launchers disable delayed expansion while forwarding external values, preserve literal `!`, capture every exact nonzero status before `popd`, and return it afterward. Source tests prove ordering/control-flow invariants; live Windows was not run.
- Managed-WSL distro boundaries use the same absolute exact grammar before WSL invocation in launcher PowerShell, sample-project MSBuild, SidecarEnsure CLI/environment handling, runtime/provisioner handling, and the final managed-WSL launcher helper: exactly `Ubuntu` or `Ubuntu-` plus a non-empty ASCII letter/digit/dot/underscore/hyphen suffix.

## Validation Evidence Ledger

| Evidence | Status | Result |
| --- | --- | --- |
| Max-confidence planning review | `passed` | Five read-only lanes synthesized in this plan. |
| Phase 0 cleanup | `passed` | Discarded experimental source/docs changes and identified generated state were removed before the fresh implementation; this plan and the selected checkout were preserved. |
| Fresh implementation | `completed` | One Bun-v1 lock-authoritative planner/application boundary now covers native, Windows copied-workspace, and managed WSL archive routes with fail-closed provenance. |
| Consolidated implementation review | `passed` | Final review `session-id-0298` validated the implementation after fix lane `session-id-0297`. |
| Focused SidecarEnsure tests | `passed` | 242 passed, 0 failed, 1 Windows-only skipped. |
| Forced source-workspace-cold Bun `1.3.14` build | `passed` | `--force` materialized exact-gitlink tracked source and ran real `bun install --frozen-lockfile --ignore-scripts` for 4,533 packages. The disposable Ghostty request used the lock-selected `#20bd361`; selected source remained on `#main` and its hashes/status were unchanged. Dependency-cache-cold proof was not run. |
| Fast suite | `passed` | 1,706 passed, 0 failed, 1 skipped. |
| `Risk=RuntimeSidecar` | `passed` | 52 passed, 0 failed, 0 skipped against the selected current-RID artifact path. |
| Windows/managed-WSL source-route tests | `passed` | Focused automated tests cover normalization ordering, frozen invocation, package provenance, cache invalidation, and selected-source immutability; this is not live platform proof. |
| Diff/conflict/stale/source checks | `passed` | Final validation lane `session-id-0296` passed diff, conflict-marker, targeted stale-wording, selected-source hash, and selected-source status checks. |
| Current docs and plan reconciliation | `passed` | Current truth, operator guidance, test guidance, plan routing, validation evidence, and manual checkpoints are reconciled for local handoff. |
| Local implementation handoff | `passed` | Commit `547a96021030029cd633691eb28e146cdb082bdb` (`Make sidecar builds lock authoritative`) records the complete implementation, tests, docs, and pre-commit plan state on `ai/fix-frozen-sidecar`. |
| Final ledger reconciliation | `passed` | The commit containing this update records the implementation SHA and final local handoff state without fabricating its own SHA. |
| Live Windows current-RID | `not run` | Manual platform checkpoint. |
| Live Windows-hosted managed Ubuntu WSL | `not run` | Manual platform checkpoint. |
| Windows UI smoke | `not run` | Manual/operator-owned checkpoint; no agent interoperability launch was attempted. |
| Consolidated IR-01..IR-06 focused tests | `passed` | `FullyQualifiedName~SidecarEnsure`: 264 passed, 0 failed, 1 Windows-only junction test skipped. |
| Consolidated diagnostics fast suite | `passed` | `Speed!=Slow`: 1,728 passed, 0 failed, 1 Windows-only junction test skipped. |
| Consolidated diagnostics `Risk=RuntimeSidecar` | `passed` | Non-GUI helper provisioned/verified the selected current-RID custom sidecar; 52 passed, 0 failed, 0 skipped. |
| Live rerun after diagnostics follow-up | `not run` | The agent did not launch CMD, PowerShell, WSL, or a Windows GUI. The committed diagnostics follow-up now requires an operator rerun of the same UNC `run-windows.cmd` route. |
| Final CR-01..CR-03 focused tests | `passed` | Historical evidence at diagnostics state `37f949bc2b993bd1ed25a70d973e3fe47f364467`, before later launcher/path mutations: `FullyQualifiedName~SidecarEnsure` passed 276, failed 0, with 1 Windows-only junction test skipped. |
| Final CR-01..CR-03 fast suite | `passed` | Historical evidence at diagnostics state `37f949bc2b993bd1ed25a70d973e3fe47f364467`, before later launcher/path mutations: `Speed!=Slow` passed 1,740, failed 0, with 1 Windows-only junction test skipped. |
| Final CR-01..CR-03 `Risk=RuntimeSidecar` | `passed` | Historical evidence at diagnostics state `37f949bc2b993bd1ed25a70d973e3fe47f364467`, before later launcher/path mutations: 52 passed, 0 failed, 0 skipped. |
| Local diagnostics handoff | `passed` | Commit `37f949bc2b993bd1ed25a70d973e3fe47f364467` (`Improve sidecar failure diagnostics`) records the diagnostics implementation, launcher, focused tests, affected playbook, and pre-commit plan state on `ai/fix-frozen-sidecar`; it was not pushed or merged. |
| Later Terminal Logger visibility mutation | `passed` focused proof only | Commit `e9b0011402212054b835cd2a3eef0b2b39c5a4e3` changed launcher visibility behavior; focused proof passed, but it does not make the earlier broad counts post-mutation evidence. |
| Later Windows path-shortening mutation | `passed` focused proof only | Commit `77fa9bc6c8dadc01eb052cbf9a40d04f080c4e29` replaced the 65-character concatenated workspace name with one 16-character combined hash; exact `WorkspaceStampUsesFullOpaqueCheckoutDiscriminatorWithoutRawSourcePath` passed 1/1. Broader post-mutation validation was not run. |
| Initial cumulative route | `failed`, then remediated | Initial build failed only because Bun `1.3.14` was absent from `PATH`, with candidate unchanged. Retry passed build, boundary 119/119, SidecarEnsure 323 plus 1 Windows-only skip, and forced source build; fast then found 1 deterministic message-contract failure after 1,985 passes/1 skip, so `Risk=RuntimeSidecar` was not run before remediation. |
| Final pre-commit cumulative route | `passed` | Full `-t:Rebuild` passed with 0 warnings/errors in 33.02s; exact prior failure 1/1 in 4.37s; boundary 119/119 in 14.49s; SidecarEnsure 323 passed/1 Windows-only skip in 16.22s; forced exact-source build in 24.67s; fast 1,986 passed/1 skip/0 failed in 180.54s; `Risk=RuntimeSidecar` 52/52 in 54.30s. Artifact `1.16.2-avalonia.dev` for `linux-x64` had identity hash `C8C579D37CB168C2561D5E00A900E9A304B78FA968FDE2A77A37AB6DA1760183`, SHA-256 `16f3df688069b0ad3c4daf430f0c96cd74a1a32edc39e5f35027b1bd9e6ee760`, size `150370432`, mode `0755`; exact source/gitlink `737a16a0`, source-lock/fingerprint evidence, 0 task processes, clean submodule, no unstaged/unmerged paths, and aligned pins/release identity were verified. This is local dev-artifact/runtime proof only. |
| Pre-merge docs reconciliation | `passed` | Exact chronology, final results, proof boundaries, and residual blockers were reconciled across all six required surfaces and staged. Product tests were not rerun after these docs-only edits and are `not applicable` to the docs-only mutation. |
| Local cumulative merge | `passed` | Merge `b49bd35920761a1d119f7e431086ef772521c75e` records parents `d524aa5140a016e7a8c43c96723145271b2adee0` then `77fa9bc6c8dadc01eb052cbf9a40d04f080c4e29` and is content-preserving relative to the accepted/validated staged candidate; cumulative product evidence therefore applies to the merge. |
| Post-merge docs reconciliation | `passed` | The six owned docs historically recorded the merge, evidence boundary, then-active local/unpushed restriction, and open manual blockers. The 2026-07-12 authorization reconciliation supersedes only that restriction; these docs-only edits do not stale product evidence. The commit containing this update is the authorized integration payload, with exact closeout results reported externally. |

## Final Bounded Diagnostics Remediation Ledger

- Review authority: final cumulative review `session-id-0293`; second remediation wave owns CR-01 through CR-03 only.
- CR-01: truncation is carried structurally through line and top-level sanitization, duplicate embedded markers are removed, and exactly one final marker survives even when every captured value is sensitive; a `Program.Main` managed-WSL process-failure regression proves the final stderr rendering.
- CR-02: complete `Authorization: <scheme> <credential>` headers, valid JSON containers on mixed causal lines, and complete JSON scalar bodies are redacted; independent cases plus a `Program.Main` process-failure regression assert credential/JSON sentinels are absent from stdout, stderr, and persisted fake-route files.
- CR-03: narrowly recognized bracketed error-code and `Wsl/Service/WSL_E_*` grammars are protected from token/path redaction, while generic relative paths still require path-shaped evidence; code-only `Program.Main` regressions prove both required diagnostic shapes reach final stderr.

## Flat Done Ledger

- [x] Diagnosed the mutable-ref/lock drift and restored the diagnostic lockfile change.
- [x] Confirmed the protected root and selected submodule were not modified by the diagnosis.
- [x] Recorded the exact experimental branch cleanup inventory.
- [x] Completed five max-confidence read-only review lanes and synthesis.
- [x] Phase 0 targeted cleanup completed after compaction.
- [x] Fresh minimal implementation completed from branch baseline.
- [x] Consolidated review validated after the final implementation fix.
- [x] Focused tests passed.
- [x] Real Bun source-workspace-cold selected-sidecar build passed with source checkout unchanged; dependency-cache-cold proof was not claimed.
- [x] Fast suite passed.
- [x] Final `Risk=RuntimeSidecar` validation passed.
- [x] Current docs and plan routing updated.
- [x] Manual Windows current-RID, Windows-hosted managed WSL, and UI checkpoints handed off honestly as `not run`.
- [x] Final implementation/docs diff and selected-source state reviewed for pre-commit readiness.
- [x] Local implementation handoff commit `547a96021030029cd633691eb28e146cdb082bdb` created on `ai/fix-frozen-sidecar` with no push or merge.
- [x] Final ledger-reconciliation update records the implementation SHA and is committed by the commit containing this statement.
- [x] Added diagnostics-only SidecarEnsure failure surfacing; the later cumulative security remediation keeps detailed `run-windows.cmd` text/binlogs off by default and exposes them only through explicit sensitive opt-in for reached build/publish stages.
- [x] Added and passed focused source regression tests for redaction, truncation, stderr propagation, launcher logs, UNC support, and original exit-code propagation.
- [x] IR-01: routed every top-level failure through bounded sanitization and made WSL/WSL-Git/distro/exact-object invocation suppression automatic.
- [x] IR-02: replaced the denylist-only whole-line filter with exact-value plus generic span redaction and independent prohibited-value tests.
- [x] IR-03: preserved safe bracketed/category/code text and made no-safe-text plus truncation reporting explicit.
- [x] IR-04: preserved stage/category/child exit metadata through copied-workspace retry, managed-WSL retry, checkout-distro validation, and default-distro probing.
- [x] IR-05: replaced line/end reads with bounded chunk capture for text streams and exact-object stderr while retaining exact-object binary stdout.
- [x] IR-06: hardened timestamp/log creation, negative nonzero handling, pre-build launcher diagnostics, stage-associated log advertising, and source/behavior tests without running Windows.
- [x] Final consolidated focused, fast, `Risk=RuntimeSidecar`, diff/conflict, and selected-source checks passed.
- [x] CR-01: preserved exactly one structural truncation marker through final top-level rendering, including all-sensitive process output, with production-path regression coverage.
- [x] CR-02: redacted complete authorization credentials and JSON object/array/scalar bodies with independent and final process-path regression coverage.
- [x] CR-03: preserved the required actionable diagnostic-code grammars while narrowing relative-path classification, with final `Program.Main` rendering coverage.
- [x] Final bounded CR-01 through CR-03 focused, fast, and `Risk=RuntimeSidecar` validation passed; live Windows remained not run.
- [x] Coordinator review/validation and local commit `37f949bc2b993bd1ed25a70d973e3fe47f364467` of the diagnostics-only follow-up completed without push or merge.
- [x] Diagnostics ledger reconciliation records the diagnostics commit SHA, final post-mutation automated evidence, and unresolved manual blocker in the commit containing this statement.
- [x] Commit `e9b0011402212054b835cd2a3eef0b2b39c5a4e3` made SidecarEnsure failure output visible with focused proof; earlier broad counts remain scoped to the preceding diagnostics state.
- [x] Commit `77fa9bc6c8dadc01eb052cbf9a40d04f080c4e29` shortened the Windows Bun workspace path to one 16-character combined hash; exact path/stamp test passed 1/1 and broader post-mutation validation was not run.
- [x] Landed the historical source branch in `origin/dev` at `77fa9bc6c8dadc01eb052cbf9a40d04f080c4e29` and historically staged that immutable source with task tip `d524aa5140a016e7a8c43c96723145271b2adee0`; local merge `b49bd35920761a1d119f7e431086ef772521c75e` now records both parents.
- [x] Reconciled current status, validation scope, integration wording, required eight-column blocker ledger, safe diagnostics guidance, and the inherited exit-1 blocker for the cumulative candidate.
- [x] Complete cumulative review, remediate the deterministic message-contract failure, and pass final executable validation.
- [x] After executable validation, record exact results and residual blockers across current-state, the active plan, applicable decision/evidence wording, this plan, plan routing, and test-selection; rerun docs hygiene/stale scans and restage before the local merge commit.
- [x] Create local merge `b49bd35920761a1d119f7e431086ef772521c75e` after review, executable validation, and pre-merge docs acceptance; keep the branch unpushed.
- [x] Record the merge SHA/parents and local/unpushed state across the six owned surfaces; historicalize transient candidate mechanics, rerun docs hygiene, and stage a separate local docs-only reconciliation payload without self-recording its future SHA.
- [x] Classify exact descendant SHA and post-commit clean/local/unpushed verification as external Git handoff obligations rather than durable pending checkboxes. The commit containing this update is the required local docs-only descendant of b49bd35920761a1d119f7e431086ef772521c75e. Its exact SHA and post-commit clean/local/unpushed verification are intentionally reported in the Git handoff rather than self-recorded.
- [x] Record that the user's explicit bare `push` on 2026-07-12 supersedes the prior task-specific no-push restriction for normal closeout.
- [x] Record the authorized route as task `HEAD` to `origin/dev` without publishing `ai/gpt56-oauth-limit`, followed by guarded protected-root fast-forward/gitlink alignment and dynamic-worktree/task-branch cleanup if safe; keep exact results in the external Git handoff.
- [ ] Operator rerun of the same UNC `run-windows.cmd` route; underlying current Windows/managed-WSL failure remains unresolved until that evidence is supplied.
