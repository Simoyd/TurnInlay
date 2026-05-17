# Sidecar Ensure Fast Warm Launch Plan

Date: 2026-05-17

Branch: `ai/cross-workspace-doc-drift`

Worktree: `/home/operator/source/repos/worktrees/OpenCodeAvalonia-cross-workspace-doc-drift`

Status: implemented; validation passed with Windows manual timing deferred; local handoff is the task-branch commit containing this update.

## Goal

Make `run-windows.cmd` start quickly for normal iteration without introducing a different command and without weakening the custom current-RID sidecar boundary.

The desired behavior is build-system-like incrementality: check the terminal output first, trust a strong current stamp when it matches, and only re-walk upstream/git/Bun dependencies when the final app-local output or repo cache is missing, stale, or explicitly forced.

## Investigation Inputs

Three read-only xhigh investigation lanes were run before this plan:

- `session-id-1081`: launcher script delay.
- `session-id-1080`: sidecar ensure/build delay.
- `session-id-1079`: app/runtime startup delay.

Synthesis:

- `run-windows.cmd` must remain the normal command.
- The main delay is pre-window sidecar ensure and app build work, not Zellij runtime startup.
- Zellij creates the shell/window first and starts `OpenCodeControl` only when a pane Start action is clicked, so prelaunch work should be fast on warm outputs.
- The current .NET ensure tool performs git/submodule/source checks before proving whether the terminal app-local sidecar is already current.
- On Windows cache miss, the current build path deletes and recopies the identity-hash Bun workspace before install/build, which defeats useful incremental behavior for rebuilds.

## Non-Goals

- Do not add a separate fast launcher as the primary answer.
- Do not accept official sidecars, ambient `PATH` sidecars, wrong-RID sidecars, arbitrary sidecar suffixes, or dynamic sidecar negotiation.
- Do not skip sidecar validation when a runtime session actually needs a sidecar.
- Do not turn Windows manual smoke into an automated claim in this plan.
- Do not change first-RC current-RID-only sidecar scope.

## Planned Implementation Shape

### B. Cheap Expected-Key Fast Path

Add an early fast path in `tools/OpenCodeAvalonia.SidecarEnsure` that computes only the cheap expected identity inputs before any expensive dependency work:

1. Resolve target directory, repo root, current RID, configuration, and dev version.
2. Read the parent-recorded `upstream/opencode` gitlink with `git rev-parse HEAD:upstream/opencode`.
3. Read/hash only small identity inputs that define staleness:
   - `upstream/opencode/package.json`
   - `upstream/opencode/packages/opencode/package.json`
   - `upstream/opencode/bun.lock`
   - `upstream/opencode/packages/opencode/script/build.ts`
   - `tools/OpenCodeAvalonia.SidecarEnsure/Program.cs`
   - `tools/OpenCodeAvalonia.SidecarEnsure/OpenCodeAvalonia.SidecarEnsure.csproj`
4. Build the same identity JSON/hash shape used by the existing cache stamp.
5. Do not run these on the fast path unless a rebuild is needed:
   - `git submodule update --init`
   - upstream `git status`
   - upstream `git rev-parse HEAD`
   - `bun --version`
   - `bun install`
   - `bun run build`
   - Windows-local upstream copy.

If a required small identity input is missing, fall through to the full strict ensure path so the existing submodule initialization/error behavior handles it.

### C. Terminal Output First, Full Verify Only On Stale/Missing/Force

Reorder the ensure flow:

1. If `--force` is not set, check app-local output first:
   - app-local executable exists at `target-dir/runtimes/<rid>/native/<executable>`
   - app-local `opencode-dev-sidecar.stamp.json` exists next to it
   - stamp schema is supported
   - stamp identity hash equals the cheap expected identity hash
   - stamp identity RID/dev version/configuration/dist/executable match the current expected values
   - stamp app-local executable SHA matches the actual app-local executable
2. If app-local is current, print a concise current-output message and return immediately.
3. If app-local is stale/missing, check the repo cache using the same identity hash and executable SHA.
4. If repo cache is current, copy only from repo cache to app-local, write the app-local stamp, and return.
5. Only when both app-local and repo cache are stale/missing, run the full strict path:
   - verify repo root with git
   - initialize/update submodule
   - validate upstream cleanliness
   - verify upstream HEAD matches parent gitlink
   - resolve Bun
   - build, validate version, cache, stamp, and copy.

This keeps normal launches incremental while preserving fail-closed rebuild behavior.

### D. Reuse Windows-Local Bun Build Workspace

Change `CopyUpstreamForWindowsBunBuild` from delete-and-recopy-every-time to stamped incremental reuse:

1. Keep the identity-hash build root under `%TEMP%\oca-b\<shortIdentityHash>\s` or an equivalent short Windows-local path.
2. Add a workspace stamp outside or inside that root recording:
   - stamp schema
   - identity hash
   - source parent gitlink/upstream commit used for the copy
   - source root path, for diagnostics only
   - excluded directory set/version
3. If the workspace stamp matches and required files exist, reuse the workspace instead of deleting it.
4. If the workspace stamp is missing/mismatched, create/refresh the workspace.
5. Prefer a deterministic mirror/update operation over full delete when practical; if implementing a safe mirror is too large, initial implementation may keep delete/recreate only for mismatched workspaces but must not delete/recreate a matching identity workspace.
6. Preserve `node_modules` for matching identity workspaces so `bun install --frozen-lockfile --ignore-scripts` can be cheap.

Guardrails:

- Never reuse a workspace whose identity stamp does not match.
- Never trust the Windows-local workspace as the final proof; the built executable still must pass version validation and be stamped in the repo cache/app-local output.
- Do not introduce cleanup of unrelated temp directories in this task.

## Implementation Order

1. Refactor identity construction into a small helper that can operate in cheap mode and full strict mode without duplicating hash/stamp shape.
2. Add app-local stamp validation helper.
3. Add repo-cache stamp validation helper reuse if current helper is too cache-specific.
4. Reorder `EnsureAsync` to return from app-local or repo-cache before strict dependency checks.
5. Update Windows Bun workspace copy logic to reuse matching identity workspace and preserve `node_modules`.
6. Update docs/playbook wording only if command behavior or validation expectations materially change.
7. Update this plan ledger with implementation and validation evidence.

## Implementation Evidence

- `tools/OpenCodeAvalonia.SidecarEnsure/Program.cs` now computes a cheap expected identity before submodule/Bun work when `--force` is not set.
- The ensure flow now returns from a current app-local executable/stamp before checking the repo cache or initializing `upstream/opencode`.
- The repo cache stamp check now validates supported schema, expected identity fields, dev version, and executable SHA before copying app-local.
- If app-local and repo cache are missing/stale, or if cheap identity inputs cannot be read, the tool falls through to the strict existing path: repo-root verification, submodule update, upstream cleanliness, parent gitlink/HEAD match, Bun install/build, version smoke, cache stamp, and app-local copy.
- `--force` bypasses app-local/cache returns and runs the strict path.
- Windows-local Bun build workspace copy now uses an identity-hash temp root with a `workspace.stamp.json`; matching identity workspaces are reused and preserve `node_modules`, while mismatched or forced workspaces are refreshed before build.
- `docs/architecture/current-state.md` and `docs/playbooks/agent-workflow-scripts.md` document the incremental app-local/cache behavior.

## Validation Plan

Minimum source-level validation:

- `dotnet build tools/OpenCodeAvalonia.SidecarEnsure/OpenCodeAvalonia.SidecarEnsure.csproj`
- `dotnet build samples/OpenCodeAvalonia.ZellijSampleHost/OpenCodeAvalonia.ZellijSampleHost.csproj -c Debug`
- `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -p:OpenCodeAvaloniaEnsureDevSidecar=false -m:1`
- `git diff --check`
- conflict-marker scan for `*.{md,cs,csproj,cmd,sln}`.

Runtime/sidecar validation for the implementation turn:

- Warm app-local path: run the ensure tool twice against the same target and prove the second run returns through the app-local current path without submodule update/Bun/copy/build.
- Stale app-local but current repo cache path: remove or redirect the app-local target in a disposable target directory, run ensure, and prove it copies from repo cache without Bun build.
- Rebuild path: use `--force` or a disposable dev version/target when safe, and prove full strict path still builds or fails closed honestly.
- Windows manual timing of `run-windows.cmd` remains manual/deferred unless the user performs it and records an accepted checkpoint.

## Validation Evidence

- passed: `dotnet build tools/OpenCodeAvalonia.SidecarEnsure/OpenCodeAvalonia.SidecarEnsure.csproj`.
- passed: strict rebuild path with current implementation hash by running `PATH="/home/operator/.bun/bin:$PATH" dotnet run --project tools/OpenCodeAvalonia.SidecarEnsure/OpenCodeAvalonia.SidecarEnsure.csproj -- --target-dir artifacts/sidecar-ensure-fast-warm-validation/app --configuration Debug --repo-root /home/operator/source/repos/worktrees/OpenCodeAvalonia-cross-workspace-doc-drift`; output initialized `upstream/opencode`, ran Bun install/build, version-smoked `1.14.24-avalonia.dev`, wrote cache stamp, and copied app-local.
- passed: warm app-local fast path by rerunning the same ensure command; output was only `App-local sidecar is current for linux-x64: .../artifacts/sidecar-ensure-fast-warm-validation/app/runtimes/linux-x64/native/opencode`.
- passed: stale app-local/current repo-cache path by running the ensure tool against `artifacts/sidecar-ensure-fast-warm-validation/cache-copy-2`; output reported `Cached sidecar is current for linux-x64 ...` and refreshed app-local without Bun build output.
- passed: `--force` strict path by running the ensure tool against `artifacts/sidecar-ensure-fast-warm-validation/force-final --force`; output reported `--force specified; skipping app-local/cache fast paths`, initialized submodule, ran Bun install/build, wrote cache stamp, and copied app-local.
- passed: `PATH="/home/operator/.bun/bin:$PATH" dotnet build samples/OpenCodeAvalonia.ZellijSampleHost/OpenCodeAvalonia.ZellijSampleHost.csproj -c Debug`; output used the current cache path and copied/confirmed app-local sidecar.
- passed: `PATH="/home/operator/.bun/bin:$PATH" dotnet build samples/OpenCodeAvalonia.DebugHost/OpenCodeAvalonia.DebugHost.csproj -c Debug`; output used the current cache path and copied/confirmed app-local sidecar.
- passed: `samples/OpenCodeAvalonia.DebugHost/bin/Debug/net10.0/runtimes/linux-x64/native/opencode --version` returned `1.14.24-avalonia.dev`.
- passed: `OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT=".../samples/OpenCodeAvalonia.DebugHost/bin/Debug/net10.0/runtimes/linux-x64/native" OPENCODE_AVALONIA_ENABLE_DEV_SOURCE_LAUNCH=0 dotnet test OpenCodeAvalonia.sln --filter "Risk=RuntimeSidecar" -p:OpenCodeAvaloniaEnsureDevSidecar=false -m:1`; Runtime tests passed 17/17.
- failed then passed on rerun: first serialized fast-suite run failed `LatestAutosaveRestoresIntoFreshSessionFromStorageRoot`; exact rerun passed 1/1.
- failed then passed on rerun: second serialized fast-suite run failed `MessagePartUpdatesDoNotReplaceAccumulatedStreamingTextWithFragments`; exact rerun passed 1/1.
- passed: third `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -p:OpenCodeAvaloniaEnsureDevSidecar=false -m:1` run passed all fast suites: Core 15/15, Runtime 216/216, Controls 170/170, DebugHost 20/20, ZellijSampleHost 27/27.
- passed: `git diff --check`.
- passed: conflict-marker scan `^(<<<<<<<|=======|>>>>>>>)` over `*.{md,cs,csproj,cmd,sln}`.
- not run: Windows GUI/manual timing of `run-windows.cmd`; deferred by user until closer to RC/manual proof.
- not run: actual Windows-local Bun workspace reuse execution; source implementation and .NET build passed in WSL, but `OperatingSystem.IsWindows()` route requires Windows execution.

## Risks And Mitigations

- Risk: trusting a stale app-local executable. Mitigation: app-local stamp must include identity hash and executable SHA, and validation must recompute the executable SHA before returning.
- Risk: cheap identity misses an input that affects the binary. Mitigation: keep the identity input list identical to the current cache identity inputs unless a deliberate decision expands it.
- Risk: skipping submodule init hides a missing submodule. Mitigation: missing cheap inputs fall through to strict ensure instead of succeeding.
- Risk: reused Windows-local Bun workspace contains stale files. Mitigation: identity-stamped reuse only; mismatched workspaces refresh; final executable remains version/hash/stamp validated.
- Risk: `--force` no longer fully verifies. Mitigation: `--force` must bypass fast paths and run the strict path.

## Flat Done Ledger

- [x] Ran three read-only xhigh investigation lanes for launcher, sidecar ensure, and runtime startup delay.
- [x] Chose B/C/D as implementation direction with user approval.
- [x] Created this durable implementation plan for post-compact handoff.
- [x] Implement cheap expected-key fast path.
- [x] Implement terminal-output-first app-local/cache short-circuit.
- [x] Implement Windows-local Bun workspace reuse.
- [x] Update docs if command behavior/validation wording changes.
- [x] Run implementation validation.
- [x] Prepare implementation handoff for the local task-branch commit.

## Manual Blocker And Bypass Ledger

- Windows manual timing/smoke: deferred; user indicated this will happen closer to RC/manual proof. Do not claim Windows GUI timing improvement without user-provided or operator-run evidence.
- Cold rebuild timing: not run in this WSL implementation turn; timing depends on Windows-local execution and Bun/cache state. Do not infer Windows timings from source changes alone.
- Sidecar rebuild proof: available in WSL with `PATH="/home/operator/.bun/bin:$PATH"`; force rebuild validation ran against the Linux current-RID sidecar. Windows current-RID GUI/timing proof remains deferred.

## Handoff Notes For Next Agent

- Start from this worktree/branch if continuing in this thread context: `/home/operator/source/repos/worktrees/OpenCodeAvalonia-cross-workspace-doc-drift`, `ai/cross-workspace-doc-drift`.
- Before edits after compact, reread `AGENTS.md`, load `worktree-flow`, and verify worktree/root/branch/status.
- The user does not want a different command as the primary solution; keep `run-windows.cmd` as the normal command and make its ensure step incremental.
