# Agent Workflow Scripts

Use this playbook for repo-specific helper-script side effects, caveats, and blocked-output reporting. It is not the generic Git workflow authority.

For protected-root, exclusive task-worktree, task-branch commit, integration, cleanup, and handoff principles, load `worktree-flow`. Use `AGENTS.md` and the WSL shell helpers below for this repo's local-`dev_local` route. Ordinary agents may read/fetch Internet remotes and may fetch/push through the guarded exact filesystem `local`; they must not mutate Internet/network remotes.

## Current WSL Workflow Parameters

| Item | Value |
| --- | --- |
| Protected root | `$HOME/source/repos/OpenCodeAvalonia` |
| Task worktree parent | `$HOME/source/repos/worktrees` |
| Integration authority | local `dev_local` with no upstream |
| Task branch names | `ai/<slug>` |
| Permanent upstream authority | `<worktree-parent>/OpenCodeAvalonia-upstream-opencode.git`, bare, sole `dev_local`, no remotes |

The old Windows checkout and `/mnt/c/...` view are not supported active dev workspaces for this environment.

## WSL-Native Process Boundary

The agent runtime metadata is authoritative for platform mode. In the declared Linux `$HOME/source/repos/...` checkout, the agent already knows it is running in WSL and must not execute extra platform-detection commands.

All agent-run commands in this context must be WSL-native Linux processes. Never invoke Windows interop executables such as `powershell.exe`, `pwsh.exe`, `cmd.exe`, Windows `git.exe`/`dotnet.exe`, or any other `.exe`; map the checkout into Windows/UNC/drive paths; probe or install Windows/WSL tools; inspect Windows PATH, registry, or install locations; build wrappers around Windows commands; or dispatch Windows-hosted CI. If a required native tool is unavailable in WSL, record the check as `blocked` or `not run`; machine-level installation and Windows CI remain operator handoffs outside the repo task.

An already-installed WSL-native `pwsh` is permitted only when a current repo route requires it; it is not permission to invoke Windows PowerShell. Windows-only launch, lifecycle, packaging, and UI procedures in this playbook are operator references for a separate Windows-native human context, never agent routes from WSL.

## Helper Script Status

The `scripts/agent-*.ps1` helpers were created as guard wrappers for the earlier Windows-path workflow. Some current helper defaults still name the retired `C:\Users\operator\source\repos\...` paths, so treat them as helper implementations with side effects, not as read-only probes, not as current WSL defaults, and not as the source of generic procedure.

WSL agents use `agent-start-task-worktree.sh`, normal native Git commits, `agent-closeout-dev-local.sh`, and `agent-cleanup-task-worktree.sh`. The restored `.ps1` helpers preserve established reusable/operator capability; remote-mutating publication and recovery entry points are operator-owned and never implicit agent authority. A `.ps1` helper is eligible from WSL only under an already-installed native `pwsh` and a current route that permits it; never launch Windows PowerShell through interop.

| Script or route | Purpose | Allowed mode | Main side effects / caveats |
| --- | --- | --- | --- |
| `scripts/agent-bootstrap-local-upstream.sh` | Create/validate and seed the permanent bare upstream authority | One operator activation after local integration | Runs from the clean protected root on `dev_local`, uses marker-owned sibling staging and atomic placement, adds exact filesystem `local` only to the initialized root submodule, and never mutates a network remote. |
| `scripts/agent-start-task-worktree.sh` | Create and initialize a WSL task worktree/branch from local authorities | Ordinary agent write-task start | Uses the shared lock, requires the permanent authority, initializes the selected gitlink offline, restores GitHub `origin`, installs filesystem `local`, and leaves the submodule detached. |
| `scripts/agent-closeout-dev-local.sh` | Diagnose readiness or integrate upstream first, then parent `dev_local` | Standalone non-mutating `--cleanup-preflight`, or explicitly authorized local closeout | Uses one fixed 600-second checked artifact/operation worker under the shared lock before the first local fetch, then freezes authority state, proves every outgoing gitlink, preserves exact ordered upstream/parent two-parent merges, advances upstream before parent, and aligns/recover-aligns the root without Internet mutation. |
| `scripts/agent-cleanup-task-worktree.sh` | Remove a dual-contained local task worktree | Explicitly authorized post-closeout cleanup | Requires parent/root/upstream/final/outgoing/branch/HEAD containment, then runs one fixed 900-second foreground readiness/delete/rescan worker before deinit/removal; it removes only task state, preserves the permanent authority/unrelated registrations, and does not globally prune. |
| `scripts/agent-start-task-worktree.ps1` | Historical/operator Windows-path task worktree creation | Operator-owned when its path/remote model is explicitly selected | Fetches remote refs and creates a branch/worktree; it is not the ordinary WSL agent route. |
| `scripts/agent-commit-task.ps1` | Guarded local task-branch commit | Write task handoff only | Stages requested paths or all changes and creates a local commit. Never use from protected root, `dev`, `main`, unresolved conflicts, secrets, or unrelated changes. |
| `scripts/agent-opencode-submodule.ps1` | Initialize/prepare/publish/verify `upstream/opencode` task state | Local preparation when selected; publication operator-owned | Local implementation does not require `PublishCurrent`; every publication action needs separate operator authority. Source reachability is not runtime sidecar proof. |
| `scripts/agent-merge-to-dev.ps1` | Established remote publication closeout | Operator-owned remote mutation only | Can publish upstream/parent refs and synchronize/clean up under its historical guarded model; ordinary agents must not invoke it. |
| `scripts/agent-merge-to-dev-fastpath.ps1` | Established prepared remote publication closeout | Operator-owned remote mutation only | Preserves the strict non-force remote path but is not an ordinary agent closeout. |
| `scripts/agent-recover-merge-closeout.ps1` | Established interrupted remote-closeout recovery | Operator-owned remote mutation/recovery only | May fetch/publish/synchronize under explicit operator authority; ordinary agents use neither this path nor implicit recovery. |
| `scripts/dotnet-test-measured.ps1` | Measure bounded `dotnet test` elapsed time | Write-mode validation only | Defaults to the canonical fast selection with an 8-minute process-tree deadline and 90-second VSTest per-test deadline with hang dumps disabled; `-TimeoutSeconds` is for known focused routes. |
| `scripts/run-fast-tests.sh` | Canonical supervised fast suite from WSL/Linux | Write-mode validation only | Runs the exact solution `Speed!=Slow` selection with an 8-minute process-group deadline and 90-second VSTest per-test deadline with hang dumps disabled. |
| `scripts/test-watchdog.sh` | Shared WSL/Linux phase watchdog primitive | Sourced by test-route scripts only | Sends TERM to the owned command process group at the named deadline, escalates to KILL after 15 seconds, and returns stage-qualified nonzero status. |
| `scripts/run-slow-tests-with-sidecar.sh` | Sidecar-aware slow-suite validation from WSL/Linux | Write-mode validation only | Bounds RID/Bun preflight at 30 seconds, provision/build at 5 minutes, and tests at 6 minutes; provisions/verifies the current-RID app-local custom sidecar and runs with a 90-second VSTest per-test deadline with hang dumps disabled. Can initialize `upstream/opencode`, require Bun/Git/network/cache availability, and write normal build/test/sidecar artifacts. |

If a script reports `[agent-workflow:blocked]`, treat it as either a real workflow blocker or a script limitation to report. Do not continue manually around a failed guard unless every documented preflight invariant is satisfied and the manual/native step is exactly the documented way to satisfy the named precondition.

## Native WSL Start/Commit Shape

When this thread has no assigned task worktree and write mode is allowed, the current WSL-native shape is:

```bash
bash scripts/agent-start-task-worktree.sh <slug> $HOME/source/repos/worktrees
```

Then run all reads, edits, validation, docs updates, and commits from that task worktree. Before committing, review status, diff, staged scope, unresolved conflicts, secret-looking files, unrelated changes, generated noise, and validation state. Commit with native Git only after the same safety checks that a helper would enforce.

## Upstream OpenCode Work

Upstream work still starts from the assigned parent OpenCodeAvalonia task worktree. Use its already initialized `upstream/opencode` only. If upstream source edits are needed, create a clean local commit on a short hyphenated branch satisfying upstream `AGENTS.md`, update the parent gitlink and aligned pins/docs, and create a local parent candidate before SidecarEnsure validation because SidecarEnsure reads `HEAD:upstream/opencode`. Do not publish merely to unlock build/test.

The local completion order is mandatory for final direct-build/QA acceptance. A coordinated source pass must connect the substantial upstream-plus-parent foundation and preserve required candidate commits, then may transfer ordinary finishing issues/unrun proof to QA under `AGENTS.md`. It must not stop at an upstream-only commit; source readiness does not satisfy final sidecar proof or authorize closeout.

1. commit the clean upstream source change locally on the short hyphenated upstream task branch;
2. create a local parent candidate that records the gitlink and aligned pins;
3. finish all required parent implementation, callers/contracts, tests, docs, and task evidence;
4. build/prove the current-RID custom sidecar when the parent runtime consumes the upstream change;
5. run final local validation and create the parent task-branch handoff commit;
6. retain the worktree and report publication as `not requested` while the gitlink remains local-only.

Do not stop the local unit between steps 1 and 5 because publication has not been authorized or because credentials, network access, or remote reachability are unavailable. A declared source-to-QA transfer changes the proof owner, not the final completion requirement. Publication concerns belong to closeout only. In this repo, generic unpublished-gitlink commit checks guard parent remote integration; they do not prohibit the local parent candidate or local handoff commit required for exact-gitlink validation.

Use short hyphenated upstream task branches satisfying `upstream/opencode/AGENTS.md`; do not create the historical `avalonia/...` shape for ordinary local work. After local integration, later human Internet publication still publishes upstream history first, verifies outgoing gitlinks, and publishes the parent second.

## Bounded Fast Suite Helper

`scripts/run-fast-tests.sh` is the canonical WSL/Linux fast route. It preserves the exact `Speed!=Slow` selection and `-m:1`, adds a 90-second VSTest per-test deadline renewed for each xUnit test, disables hang dumps, and uses the shared phase supervisor to cap the complete command at 8 minutes. Extra arguments before `--` can provide focused filters, loggers, or result directories; post-boundary filter-shaped tokens cannot suppress the default, and dump-policy overrides are rejected only in the VSTest option region. Missing GNU `timeout` is a fail-closed blocker rather than an unbounded fallback. `scripts/dotnet-test-measured.ps1` remains the bounded native Windows/PowerShell counterpart for local validation and the default PowerShell merge-validation route; the GitHub CI workflow has been removed. Positional/remaining arguments bind to the child while `-TimeoutSeconds` is named-only; it inserts missing VSTest options before `--`, recognizes separate and `--name=value` forms before that boundary, rejects retained pre-boundary hang dumps, preserves quoted argument boundaries, and reports cleanup failure if tree termination does not settle within 15 seconds.

## Sidecar-Aware Slow Suite Helper

`scripts/run-slow-tests-with-sidecar.sh` is the normal WSL/Linux route for all-slow validation, slow risk groups, and exact slow tests. The helper bounds RID/Bun/external preflight at 30 seconds, provisioning/build at 5 minutes, and the test phase at 6 minutes, reports the failed/timed-out stage, and applies the 90-second VSTest per-test deadline renewed for each xUnit test with hang dumps disabled. It provisions the supported current-RID custom sidecar even when the selected slow tests do not directly consume it, keeping one fail-closed slow-test environment. It runs from the repo root or any child path through its script location and does not launch DebugHost or any GUI app. `Risk=RuntimeWslLifecycle` remains a documented Windows-host exception.

Default usage:

```bash
bash scripts/run-slow-tests-with-sidecar.sh
```

Focused runtime-sidecar usage:

```bash
bash scripts/run-slow-tests-with-sidecar.sh --filter "Risk=RuntimeSidecar"
```

Under the named preflight watchdog, the helper resolves the current .NET RID from `dotnet --info` (`RID:`), normalizes distro-specific Linux RIDs such as `ubuntu.24.04-x64` to the portable artifact RID used by SidecarEnsure/runtime resolver (`linux-x64` or `linux-arm64`), and falls back to a narrow `uname` portable OS/architecture map when the .NET RID is unavailable. It then builds `samples/OpenCodeAvalonia.DebugHost/OpenCodeAvalonia.DebugHost.csproj` in Debug with `OpenCodeAvaloniaEnsureDevSidecar=true` and `OpenCodeAvaloniaPackageManagedWslSidecar=false`, verifies the exact stamped development executable under `samples/OpenCodeAvalonia.DebugHost/bin/<Configuration>/net10.0/runtimes/<portable-artifact-rid>/native`, and checks executable permission for non-Windows RIDs. The native directory becomes `OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT` for the test step; the helper defensively clears the removed legacy source-launch environment. Runtime launch still performs bounded duplicate-safe stamp verification and immutable one-shot byte binding immediately before process creation. The test step also passes `OpenCodeAvaloniaEnsureDevSidecar=false` and `OpenCodeAvaloniaPackageManagedWslSidecar=false` to avoid re-running sidecar ensure through solution builds.

Cold provisioning can initialize/update `upstream/opencode`, require the parent gitlink to match, require Git and Bun, run `bun install` and the OpenCode sidecar build, use external package/cache state, populate `artifacts/opencode-sidecars/...`, and write app-local DebugHost `bin/`/`obj/` outputs. SidecarEnsure and the slow-suite helper first honor a runnable native `bun` on `PATH`; when non-interactive shell PATH omits Bun, SidecarEnsure resolves an existing install from `$BUN_INSTALL/bin/bun`, the user `.bun/bin` or `.local/share/bun/bin` directory, then the bounded system list (`/usr/local/bin`, `/usr/bin`, `/opt/bun/bin`, plus `/opt/homebrew/bin` on macOS or `/home/linuxbrew/.linuxbrew/bin` on Linux). Unsafe relative/control-containing roots, PATHEXT script shims, and non-executable candidates are ignored, allowing a valid lower-precedence installation to be selected. Ordinary MSBuild-triggered SidecarEnsure therefore does not require callers to patch PATH for a standard existing installation. Neither route downloads Bun or mutates shell profiles. Report missing Bun after those checks, unavailable caches/network/package dependencies, unsupported current RID, submodule failures, gitlink mismatch, or missing/non-executable app-local sidecar as `blocked` unless the task explicitly scopes a different proof route. Do not replace this route with fake sidecars, unrelated executables, official sidecars, or source-only proof when claiming live `Risk=RuntimeSidecar` validation.

When source build inputs contain canonical direct GitHub workspace dependencies with mutable refs, SidecarEnsure derives one plan from Bun text lock v1 and requires an immutable lock-selected commit plus valid SRI. It applies the plan only to an exact-gitlink disposable tracked-source workspace/archive, verifies the normalized inputs, and keeps `bun install --frozen-lockfile --ignore-scripts`; unsupported or ambiguous relevant evidence fails before Bun. Native, Windows copied-workspace, and managed WSL archive routes use the same plan and stamp identity. A forced fresh disposable workspace proves **source-workspace-cold** behavior only; call it **dependency-cache-cold** only when the dependency cache was separately isolated and proven empty.

Managed WSL packages use manifest schema 2. Selected-source builds carry exact `normalized-selected-source` provenance; an explicit trusted raw executable carries `explicit-prebuilt`. Schema 1 packages are stale and require repackaging, and package reuse, runtime installation, and resolver stamps require matching schema-2 provenance.

## Local Closeout To `dev_local`

Ordinary agents use one local integration algorithm:

- closeout requires explicit authority or a bare `push it` after the agent created the task-branch commit; validation remains a prerequisite owned by the active QA/closeout lane
- `dev_local` and `ai/*` have no upstream; project remote metadata exists for ordinary reads/fetches, not implicit publication
- upstream `dev_local` lives in the permanent bare authority; initialized submodules keep exact GitHub `origin` for manual use and exact filesystem `local` for ordinary helpers
- exact task path, Git worktree registration, branch binding, shared common Git directory, tracked-clean task parent/upstream state, exact gitlink/HEAD identity, conflict/operation-state absence, protected-root full cleanliness, and the shared local lock are mandatory
- `--cleanup-preflight` acquires that same lock and runs the same prerequisites and non-deleting readiness worker as automatic closeout, then exits without fetching, aligning/recovering the root, advancing either authority, updating provenance, changing registration, or deleting files; a prior standalone pass never replaces the automatic pass
- normal closeout runs the fixed 600-second readiness worker under lock immediately before the first task-submodule filesystem-local fetch and therefore before root recovery/alignment, upstream/parent advancement, or provenance completion; `--prepare-divergence` intentionally omits that automatic gate and is mutating: it can fast-forward eligible upstream filesystem-local `dev_local` before preparing parent divergence. Run incoming readiness, applicable validation, and outgoing-history/hook checks before invoking preparation; preserve the ordered merge and validate the resulting candidate afterward. Preparation does not advance parent `dev_local` or authorize Internet publication.
- collect every distinct outgoing/final upstream gitlink, require final upstream history to retain them, and advance the permanent upstream ref before parent advancement; stale/missing/uncontained history blocks first
- equal/already-contained tips are no-ops; a task tip descending from `dev_local` fast-forwards the protected root with `merge --ff-only`
- upstream and parent divergence are each prepared only in their task worktree with a real ordered `merge --no-ff --no-commit`; preserve/commit it, update the parent gitlink after upstream merge, obtain final proof, and retry local closeout. For the upstream retry only, the helper derives the immediately preceding parent-selected gitlink for the final transition; when it diverges from the frozen authority, the final selected upstream commit must itself be the exact two-parent task-first/authority-second merge—reversed, wrong, octopus, replacement, and hidden post-merge shapes block before either authority advances. For a parent retry, the exact pending task/dev pair remains persistent after authentication and through upstream, root preparation, parent fast-forward, root alignment, and readiness; a newer parent frontier transactionally replaces the authenticated pair before the next ordered merge, and successful parent containment plus root readiness consumes the pair and advances verified provenance.
- no ordinary agent helper pushes or mutates Internet/network refs, tags, releases, or APIs, or invokes the operator PowerShell publication/recovery paths; guarded exact-filesystem `local` fetch/push remains the ordinary upstream integration route
- one readiness source of truth obtains checked complete NUL inventories from both parent and initialized upstream, retains scope plus `??`/`!!` plus relative path for every unknown, applies literal known-owner collapse, validates Live Smoke and every known owner, and rejects partial-output/nonzero inventory, tracked-file, symlink-search, or nested-Git-search producers; no ignore-derived heuristic, owner registry, manifest, or second classifier grants deletion authority
- unknown diagnostics are display-only: lexical scope/status/parent-directory groups sort deterministically, root files group by exact filename, and output includes total/omitted counts with at most 32 groups and three relative examples per group; it prints no absolute path or file content, while the complete unknown set still blocks
- cleanup requires local `dev_local` containment, exact ownership, tracked cleanliness, no conflicts, and complete classification of all untracked/ignored content; after that complete unknown-content proof, recognized leaves collapse to the nearest generated owner before expensive safety checks and exact deletion; known disposable owners are `artifacts`, `TestResults`, `.vs`, `.idea`, `coverage`, each top-level or nested `bin`/`obj`, upstream root- or package-level `node_modules`/`.bun`/`.turbo`/`.cache`/`dist`, exact ignored upstream QA owners `packages/app/e2e/playwright-report`, `packages/app/e2e/test-results`, and `packages/sdk/js/tsconfig.tsbuildinfo`, and ignored upstream `.opencode` package state limited to `node_modules`, `package.json`, `package-lock.json`, and `bun.lock`; unknown content, authored `.opencode` content, nested Git metadata, tracked files, persistent data, and arbitrary binaries outside an admitted generated owner block; owner/ancestor symbolic links block, while generated symlinks strictly below a recognized owner are unlinked without traversal
- the root parent `.ui-snapshots` tree is also one generated owner, admitted only with ignored (`!!`) status; custom snapshot `--out` paths, unignored snapshots, and similarly named trees do not gain authority. Only seventeen exact ignored regular-file leaves under the assigned upstream `.husky/_/` are admitted individually: `.gitignore`, `h`, `husky.sh`, `pre-commit`, `pre-merge-commit`, `prepare-commit-msg`, `commit-msg`, `post-commit`, `applypatch-msg`, `pre-applypatch`, `post-applypatch`, `pre-rebase`, `post-rewrite`, `post-checkout`, `post-merge`, `pre-push`, and `pre-auto-gc`. This is the pinned Husky 9.1.7 generator set, not a dynamic registry. Its containing directory is not an owner (the inner `.gitignore` ignores the leaves); directories at allowed filenames, leaf/ancestor links, and all other contents under that generated boundary—including nested `bin`/`node_modules`—are rejected before generic generated-folder admission. The remover validates the entire collection before deleting any of those leaves, so removing the generated `.gitignore` does not trigger a mid-loop ignore recheck; the existing final checked rescan still runs.
- tracked `.husky/pre-push`, generated dispatchers, and dependencies remain available through integration, including preparation's possible upstream push. Ordinary Git hooks remain active: the project pre-push checks Bun compatibility and runs `bun typecheck` through the root Turbo graph. Only the existing post-containment artifact worker removes admitted generated outputs; do not pre-delete dispatchers/dependencies, override hook configuration, or disable hooks to get through closeout.
- cleanup independently proves protected-root alignment and permanent-authority containment of final/outgoing gitlinks, initialized upstream HEAD, and every local upstream branch; after task deinitialization and every worktree-removal outcome it explicitly restores protected-root registration, no-fetch exact-gitlink detached alignment, clean state, and the exact `origin` plus filesystem `local` remote shape before branch/provenance deletion or blocker reporting; it removes only task state and preserves unrelated active/stale registrations and the permanent authority
- cleanup emits bounded `[agent-workflow:progress]` stage/status transitions, with only safe owner/unknown counts where useful; Git removal stderr is captured and never replayed while inherited stdout remains visible, so the expected normal refusal is reported as a controlled transition to the single guarded force attempt and a final failure still reports only the sanitized fail-closed blocker
- one generic per-repository operation-state predicate resolves Git-owned paths through each repository's own `git rev-parse --path-format=absolute --git-path`: merge (`MERGE_HEAD`, `MERGE_AUTOSTASH`), merge/apply rebase and `git am` (`rebase-merge`, `rebase-apply`), cherry-pick/revert (`CHERRY_PICK_HEAD`, `REVERT_HEAD`, `sequencer`), bisect (`BISECT_LOG`, `BISECT_START`), and notes merge (`NOTES_MERGE_PARTIAL`, `NOTES_MERGE_REF`, `NOTES_MERGE_WORKTREE`) all block parent or initialized-submodule destruction and are preserved for operator resolution
- after containment and clean tracked state, one foreground fixed 900-second worker reruns readiness, deletes only guarded ignored untracked `artifacts/live-smoke/` plus prevalidated literal known owners, then performs a checked rescan; failure or timeout blocks before submodule deinit, worktree removal, branch deletion, or provenance cleanup, though an interrupted worker may have reduced only already-admitted generated outputs
- both bounded phases require GNU `timeout`, use TERM then a 15-second KILL escalation, classify ordinary nonzero separately from statuses 124/137, and permit no environment/caller override, retry, polling, or unbounded fallback
- if normal Git removal refuses an otherwise eligible worktree that had an initialized clean submodule, one `git worktree remove --force` attempt is allowed; never repeat it for locks or use raw recursive deletion
- cleanup assumes no hostile concurrent filesystem replacement between its checks and path-based deletion; object-bound/attested deletion hardening is an excluded expansion, not a claimed guarantee

The operation matrix targets the repository-supported Git 2.43/core operation families. `ORIG_HEAD`, `FETCH_HEAD`, `COMMIT_EDITMSG`, `MERGE_MSG`, `MERGE_MODE`, `SQUASH_MSG`, `REBASE_HEAD`, `AM_HEAD`, `AUTO_MERGE`, ordinary stash/original refs, `rr-cache`, and transient lock files are supporting, historical, redundant, non-resumable, or cooperative-process state and do not independently block cleanup. A lone recognized primary entry still blocks and is never auto-deleted or repaired. If the repository's supported Git family changes, review this finite inventory rather than adding a runtime version gate or claiming universal future-Git coverage.

The restored PowerShell publication, fast-path, submodule, and recovery helpers remain available only to an explicitly authorized operator route. They are not a second ordinary agent closeout algorithm.

The final closeout candidate must commit current source, tests, workflow docs, and applicable task evidence before closeout. Evidence can live in owning docs; an existing dated ledger is maintained only when the active role permits it. A provisional source handoff does not authorize closeout or waive final validation. Post-closeout ref/root/worktree/branch/provenance facts belong in the final operational response and final state line; do not allocate a second docs-only worktree merely to rewrite a receipt after cleanup removes the owning worktree.

For docs-only changes that do not alter code/build/test/runtime/public contracts, use `docs/playbooks/docs-maintenance.md` and record why product build/tests are not applicable. For code/runtime changes, use `docs/playbooks/test-selection.md`.

## Line Endings

`.gitattributes` keeps the repo WSL-first with LF text normalization and binary exceptions. Do not add CRLF exceptions for `.cmd`, `.bat`, `.ps1`, or other Windows-facing files unless a concrete Windows tool failure proves one is required. Keep any future renormalization as an intentional, isolated change instead of mixing it into feature, runtime, sidecar, or docs work.

## Windows App Launchers

This section documents operator-owned behavior for a separate Windows-native human context. A WSL agent does not execute, probe, troubleshoot by trial, or wrap these commands through Windows interop. If Windows launcher validation is requested while the agent is in WSL, return the exact operator command/checkpoint as a handoff and report it as `not run`.

Ordinary `run-windows.cmd` use records only launcher stage/exit metadata in `launcher.log`; detailed MSBuild text logs and binary logs are disabled by default. Both Windows launchers keep delayed expansion disabled while external paths and arguments are forwarded, preserve literal `!` characters, treat every exact nonzero child status as failure, and return the original child status after `popd`.

Every stage-qualified reference to detailed text/binlogs below is conditional on explicit `OPENCODE_AVALONIA_ENABLE_SENSITIVE_BUILD_DIAGNOSTICS` opt-in. Those files are produced only for build/publish stages that are actually reached; ordinary launches never produce them.

Windows development artifact roots are checkout-scoped. `scripts/resolve-windows-dev-artifact-root.ps1` unifies the `\\wsl$`/`\\wsl.localhost` aliases and distro case while preserving case-sensitive Linux path segments; mapped-drive checkout aliases fail closed and must use stable UNC input. It hashes that canonical identity and resolves `%TEMP%\OpenCodeAvalonia\dotnet-artifacts\<checkout-key>\run-windows` or `...\debug-windows`; a fully written temporary identity is atomically moved into the `.checkout-root` stamp and mismatches fail closed. Both `bin` and generated `obj`/compiled AXAML live below that root, so protected-root and task-worktree launches cannot overwrite each other's UI binaries. Any unkeyed `%TEMP%\OpenCodeAvalonia\dotnet-artifacts\run-windows` or `...\debug-windows` examples retained in historical prose are obsolete shorthand rather than a valid current path.

`run-windows.cmd` and `debug-windows.cmd` are side-effecting Windows smoke launchers for this WSL checkout. They map the WSL UNC checkout through `pushd`, run Windows `dotnet`, route .NET artifacts under `%TEMP%\OpenCodeAvalonia\dotnet-artifacts\...`, and preserve the underlying exit code. `run-windows.cmd` makes the Zellij SampleHost build target authoritative by running `dotnet build` with dev-sidecar and managed WSL package staging enabled, then publishes the narrow `OpenCodeAvalonia.OpenCodeLauncher.exe` helper as a framework-dependent `win-x64` app into the same Windows-local source-dev artifact target before verifying the expected built exe/helper files exist and launching the sample exe directly with `start /wait`; it no longer pre-runs `tools/OpenCodeAvalonia.SidecarEnsure` or launches through `dotnet run`. Before workspace checks, UNC `pushd`, or MSBuild, each invocation clears and regenerates its timestamp, uses the fixed safe `timestamp-unavailable` fallback when generation returns no value, creates `%TEMP%\OpenCodeAvalonia\dotnet-artifacts\<checkout-key>\run-windows\diagnostics\<timestamp>\`, and immediately creates `launcher.log`. The launcher prints that directory before build work and on every later failure, keeps child console output live, and records only launcher stage/exit metadata in `launcher.log`; it does not copy raw child output there. Detailed text/binlogs are produced by the MSBuild file/binary loggers only for build or publish stages that were reached, and failure output lists only logs that can exist for that stage. Every numeric nonzero child status, including a negative crash code, is treated as failure; the original status is captured before `popd` and returned afterward. `debug-windows.cmd` keeps the existing DebugHost route: it pre-runs `tools/OpenCodeAvalonia.SidecarEnsure` with visible failures, builds DebugHost, then launches the built exe. Both launchers use the Windows user home directory as the no-argument default workspace instead of inheriting CMD's current directory or forcing the repo root, because CMD can fall back to `C:\Windows` when launched against a WSL UNC path from PowerShell. For WSL UNC checkouts, sidecar ensure runs repo/submodule Git checks through WSL `git` and prepares the Windows-local Bun build workspace through WSL tar so Windows Git/UNC symlink behavior is not treated as authoritative source dirtiness.

SidecarEnsure has one final safe-rendering boundary for all nonzero top-level failures; arbitrary exception messages are never written directly. Its own progress messages are sanitized and child process streams are retained rather than forwarded raw, so SidecarEnsure output captured by MSBuild is already sanitized. Failures retain a bounded stable stage, category, exception type, child exit code when available, and useful causal lines. Sensitive WSL, WSL-Git, distro-probe, and exact-object requests suppress command arguments and environment values independently of text sanitization. Diagnostic sanitization replaces exact request-known values and conservatively replaces path/relative-path, URL/Git-spec, credential/token, integrity/hash/base64, environment-assignment, and JSON spans with stable placeholders while preserving safe surrounding text such as `[ERROR]`, `ETIMEDOUT`, and other uppercase process/network codes. If no useful safe text remains, the failure still reports its category/exit context and says no text was safely reportable. Text stdout/stderr and exact-object stderr are read in bounded chunks rather than unbounded lines; each retained text stream is capped at 32 KiB, combined retained text is capped at 64 KiB, rendered failure detail is capped at 4 KiB, and `[output truncated]` is emitted even when all retained content was redacted. Exact-object binary stdout remains complete because it is validated product input. The current operator-reported Windows/managed-WSL functional failure is not diagnosed or fixed by this diagnostics behavior. The operator must rerun the same UNC `run-windows.cmd` command and provide the printed launcher diagnostic location plus sanitized stderr for the next diagnosis.

`run-windows.cmd` disables the MSBuild Terminal Logger for its build and publish commands with `--tl:off`. This keeps SidecarEnsure's sanitized high-importance stderr visible in the console instead of showing only the trailing `MSB3073`. To collect detailed diagnostics, an operator must explicitly set `OPENCODE_AVALONIA_ENABLE_SENSITIVE_BUILD_DIAGNOSTICS`; the launcher then warns that the output is sensitive, clears `MSBUILDLOGALLENVIRONMENTVARIABLES`, sets binary-log `ProjectImports=None`, and writes detailed text/binlogs under ignored `artifacts/run-windows-sensitive-diagnostics/<timestamp>/`. Minimize retention, review the files for secrets before sharing, and securely delete them after use.

When `debug-windows.cmd` or a current-RID Windows dev-sidecar build reuses a stamped copied Bun workspace under `%TEMP%\oca-b\<identity>\s`, SidecarEnsure preserves the existing checkout-isolated reuse lifecycle, clears disposable `node_modules` before frozen install, and validates the stamped source/normalization identity. If the reused workspace's `bun install` or `bun run build` fails, the tool logs that the copied workspace may be stale/corrupt, refreshes it once through the existing safe copy path, reapplies/verifies normalization, retries install/build once, and reports that the refresh was attempted if the retry fails. Fresh workspace failures are not retried, and global Bun caches are not removed. The honest manual next step for a Windows-only failure is for the operator to rerun `debug-windows.cmd` from a separate Windows-native context; a WSL agent never runs it.

Operators can set `OPENCODE_AVALONIA_MANAGED_WSL_BUILD_DISTRO=Ubuntu` or a safe `Ubuntu-*` name before running the launchers to pass an explicit managed WSL package build distro through SidecarEnsure and the sample project package targets without adding app-level DebugHost/Zellij arguments. The suffix must be non-empty and use only ASCII letters, digits, dot, underscore, or hyphen. Both launchers' PowerShell checks, both sample projects' MSBuild checks, SidecarEnsure CLI/environment handling, runtime/provisioner handling, and the final managed-WSL launcher helper enforce that absolute exact grammar before invoking WSL; quotes, spaces, shell metacharacters, path separators, percent expansion, non-ASCII, and control characters fail closed.

These launchers are manual/operator UI validation routes. A WSL agent must not run them, Windows `dotnet`, or equivalent GUI/app commands through interop. An explicit Windows validation request in a WSL thread is an operator handoff, not authorization to change the agent's execution platform. Report the checkpoint as `not run` or `blocked on operator validation`.

The Windows-native operator may run:

```powershell
& "\\wsl.localhost\Ubuntu-24.04\home\operator\source\repos\OpenCodeAvalonia\run-windows.cmd" --workspace "<path-to-workspace>"
& "\\wsl.localhost\Ubuntu-24.04\home\operator\source\repos\OpenCodeAvalonia\debug-windows.cmd" --workspace "<path-to-workspace>"
```

These launchers can initialize/verify `upstream/opencode`, build/cache the current-RID dev sidecar through the .NET ensure tool, copy app-local runtime assets, and open windows on the operator's desktop. On warm outputs the ensure tool validates the app-local provenance stamp first and can return before submodule/Bun work; stale app-local outputs can copy from the repo-local stamped cache before a rebuild is attempted. Windows copied workspaces follow the lock-authoritative, frozen-install lifecycle described above. Never run the launchers through agent WSL interoperability. Do not claim Windows current-RID, Windows-hosted managed Ubuntu WSL, or GUI proof passed unless the separate operator checkpoint was actually run and recorded.

## OpenCode Provider-Setup Launchers

`opencode-dev-windows.cmd` and `opencode-dev-wsl.cmd` are manual/operator launchers for OpenCode's own interactive provider setup flow in the source-dev profile. They are side-effecting TUI/CLI routes, not automated validation, and a WSL agent never runs them through Windows interop. The dev launchers expect `run-windows.cmd` to have staged the repo-selected custom artifacts and the framework-dependent `OpenCodeAvalonia.OpenCodeLauncher.exe` helper under `%TEMP%/OpenCodeAvalonia/dotnet-artifacts/<checkout-key>/run-windows/bin/OpenCodeAvalonia.ZellijSampleHost/debug/`; they execute that staged helper directly for Windows and managed WSL resolution/launch handoff, fail clearly if the helper or sidecar files are missing/stale, and never build the helper from source or use ambient `opencode` from `PATH`.

The source-dev launchers use the same checkout-root resolver as `run-windows.cmd`; the effective helper path is `%TEMP%/OpenCodeAvalonia/dotnet-artifacts/<checkout-key>/run-windows/bin/OpenCodeAvalonia.ZellijSampleHost/debug/`. They never fall back to another checkout's older global artifact tree.

Portable Zellij SampleHost packages include `opencode-package-windows.cmd`, `opencode-package-wsl.cmd`, `open-opencode-package.ps1`, and the narrow non-product `OpenCodeAvalonia.OpenCodeLauncher.exe` helper next to `opencodeavalonia-package.json`. Package launchers require that adjacent marker/install id and fail closed instead of falling back to `source-dev`. The helper validates the packaged/app-local current-RID sidecar or provisions/resolves the packaged `runtimes/linux-x64/native` WSL archive through runtime manifest/hash/archive validation. Windows current-RID launchers direct-exec OpenCode with inherited console IO; managed WSL launchers route the final `wsl.exe` handoff through the helper's `ProcessStartInfo.ArgumentList` path so diagnostics include target/profile/root, helper key-presence checks, resolved distro, Linux path empty/relative state, resolved `wsl.exe`, and argument count without logging raw OpenCode arguments or secrets.

Launcher defaults:

- no arguments opens the OpenCode TUI for provider setup while preserving the normal user/tool environment;
- raw OpenCode CLI arguments require the explicit PowerShell `-Cli` switch;
- `serve`, `--print-logs`, managed WSL runner readiness markers, redirected runtime process IO, `start /wait`, official sidecars, old caches, and ambient `PATH` OpenCode executables are not launcher execution paths;
- Windows source-dev state is `%LOCALAPPDATA%/OpenCodeAvalonia/source-dev/sidecar-state/`; Windows package state is `%LOCALAPPDATA%/OpenCodeAvalonia/<installId>/sidecar-state/`;
- WSL state uses the same logical label but a separate native Linux store: `$HOME/.local/state/opencodeavalonia/<label>/sidecar-state/` inside the selected Ubuntu WSL distro;
- Windows and WSL credentials/config are profile-label aligned but physically separate; launchers do not copy credentials between stores;
- launchers set only `OPENCODE_AVALONIA_ENVIRONMENT_ROOT` and `OPENCODE_DISABLE_AUTOUPDATE=1` for OpenCode-owned state isolation, scrub unsupported legacy OpenCode state/control variables while preserving provider/user variables, and verify each WSL mutable child root is native/non-DrvFs before exec.

Close DebugHost/Zellij SampleHost before running provider setup for the same profile unless a future task adds a real same-profile lock. Provider setup mutates auth/config/DB state and requires operator-owned credentials; report it as manual validation when not explicitly run.

## Blocked Output

When a script or native workflow step fails, copy the useful blocked output into the active plan or final response. Include:

- stage
- reason
- command and working directory when present
- task branch and task worktree
- parent commit or dirty state
- submodule branch/commit and remote when relevant
- whether validation, local closeout, operator publication, or cleanup was attempted
- next honest action

Do not continue manually past a failed guard unless the manual/native step is the documented way to satisfy the named precondition and every safety invariant has already been checked.

## Final Reporting Cheat Sheet

Carry these fields into status/final reporting when relevant:

- local handoff: task branch, task worktree, commit hash, remaining status, validation evidence, and manual blocker/bypass ledger state
- upstream submodule work: upstream branch, upstream commit, parent branch, parent commit, gitlink reachability, sidecar proof state, and validation evidence
- local closeout: final `dev_local` commit, validation evidence, final gitlink state, cleanup result, and whether the local task branch/worktree were removed
- blocked handoff: blocked stage, reason, command/working directory when present, branch/worktree, dirty state, local-closeout/operator-publication/cleanup attempt state, next honest action, and whether any partial work is committed
