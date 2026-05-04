# RC Working Integration Plan

Date: 2026-05-04

## Scope

Consolidate the local RC research and implementation branches into one current RC working branch/worktree for continued pre-RC implementation.

This integration does not push to `origin/dev`, merge into `dev`, or clean up the older task worktrees. Cleanup should happen only after the single RC branch is accepted or merged through the normal closeout flow.

## Branches Consolidated

| Branch | Commit | Integration state | Notes |
| --- | --- | --- | --- |
| `ai/rc-broad-research` | `07f238f` | Merged | Adds the completed broad research synthesis and routing updates. |
| `ai/runtime-session-runner-foundation` | `7d6b977` | Merged | Adds runtime session runner foundation, cross-workspace/WU6 isolation, sidecar startup security, docs, tests, and handoff notes. |
| `ai/cross-workspace-sidecar-isolation` | `fabf4af` | Merged as superseded parent | The branch is represented in the RC branch history with the `ours` strategy because the later cross-workspace/WU6 implementation already present in `ai/runtime-session-runner-foundation` is the selected tree content. |

## Done Ledger

| Item | Status | Evidence |
| --- | --- | --- |
| Create single RC integration worktree | Complete | `scripts/agent-start-task-worktree.ps1 -TaskSlug rc-working-integration` created branch `ai/rc-working-integration` at `C:\Users\operator\source\repos\worktrees\OpenCodeAvalonia-rc-working-integration`. |
| Merge broad research branch | Complete | `git merge --no-ff ai/rc-broad-research` succeeded. |
| Merge runtime implementation branch | Complete | `git merge --no-ff ai/runtime-session-runner-foundation` required docs conflict resolution in `AGENTS.md`, `docs/architecture/current-state.md`, and `plans/README.md`. |
| Reconcile current routing docs | Complete | Conflict resolution preserves the broad research synthesis route plus the newer implementation truth that runner foundation, cross-workspace/WU6 isolation, and sidecar startup security are implemented. |
| Review old cross-workspace branch | Complete | The standalone branch is superseded by the later implementation branch and was merged with the `ours` strategy to preserve the newer integrated tree while making it an ancestor of this RC branch. |
| Run validation | Complete | Conflict-marker search passed, `git diff --check` passed with normal LF-to-CRLF warnings only, build passed, the initially failed fast-suite test passed on exact rerun, and the final fast-suite rerun passed. |
| Commit single RC working branch handoff | Pending | Commit hash will be recorded after validation and commit. |

## Manual Blocker And Bypass Ledger

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| Old task worktree cleanup | Single visible working branch/worktree hygiene | User authorization after accepting or merging the integrated branch | Cleanup deletes task worktrees/branches and should not be done implicitly during this local consolidation request | Leave stale worktrees in place and report them | Not requested | Open, non-blocking | Ask or wait for explicit cleanup/merge-to-dev instruction. |

## Validation Plan

- `git status --short --branch` after conflict resolution.
- Conflict-marker search for Markdown and `AGENTS.md`.
- `git diff --check`.
- `dotnet build OpenCodeAvalonia.sln`.
- `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"`.

## Validation

- Integration status check after conflict resolution: `git status --short --branch` showed no unresolved merge once conflicts were staged and committed; after the superseded cross-workspace parent merge, only this plan had a pending update.
- Conflict-marker search: `git grep -n -E "^(<<<<<<<|=======|>>>>>>>)" -- . ':!upstream/opencode/node_modules' ':!**/bin/**' ':!**/obj/**'` passed with no matches.
- Whitespace check: `git diff --check` passed with normal LF-to-CRLF working-tree warnings only.
- Build: `dotnet build OpenCodeAvalonia.sln -m:1` passed with 0 errors and `NU1900` warnings from the unavailable `https://www.myget.org/F/discord-net/api/v3/index.json` vulnerability-data source; the build refreshed the app-local current-RID dev sidecar with version `1.14.24-avalonia.dev`.
- Initial fast suite: `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1` failed one runtime test, `ImportedSnapshotMessagesParticipateInRuntimeActionVisibilityAndUndoTargeting`, while Core, Controls, and DebugHost tests passed. The failure was not reproduced on exact rerun.
- Exact failed-test rerun: `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName=OpenCodeAvalonia.Runtime.Tests.OpenCodeRuntimeSessionTests.ImportedSnapshotMessagesParticipateInRuntimeActionVisibilityAndUndoTargeting" -m:1` passed: 1 passed, 0 failed.
- Final fast-suite rerun: `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1` passed: Core 15, Runtime 179, Controls 170, DebugHost 20; 384 total passed, 0 failed, with the same `NU1900` warnings from the unavailable MyGet vulnerability-data source.
