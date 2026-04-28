# Sidecar Gitlink Guard Test Plan

Date: 2026-04-28

## Problem
The custom sidecar build path is working, but the runtime resolver rejects the freshly built sidecar because the tracked upstream gitlink and the resolver's expected fork commit drifted apart.

Current mismatch:
- Parent repo gitlink for `upstream/opencode`: `22e515ae8b2b64d766ae2fd198aa0b68eb50c71b`
- `OpenCodeRuntimeSidecarResolver.ExpectedForkCommit`: `6946c54e5d8160ecc16620770cd7dfbfd57590b6`

How it happened:
- Commit `e4b9956 Fix overflow compaction replay projection` advanced the submodule gitlink from `6946c54` to `22e515a`.
- That commit did not update `src/OpenCodeAvalonia.Runtime/OpenCodeRuntimeSidecarResolver.cs`.
- `dotnet run --project samples/OpenCodeAvalonia.SampleHost` still builds/copies the sidecar, but the generated stamp correctly says `22e515a`, and the stale resolver pin rejects it.

## Scope
- Fix the current resolver pin so it matches the parent-recorded `upstream/opencode` gitlink.
- Add one very fast, superficial regression test that catches future gitlink/resolver-pin drift without building or running the sidecar.
- Keep the fix on a normal OpenCodeAvalonia task worktree/branch. No protected-root edits are needed.

## Out Of Scope
- No sidecar release publication.
- No multi-RID sidecar matrix work.
- No upstream OpenCode source changes unless inspection proves the recorded gitlink itself is wrong.
- No redesign of sidecar provenance policy in this slice.
- No reliance on ignored `artifacts/` or `bin/` cache state for the guard test.

## Acceptance Criteria
- `OpenCodeRuntimeSidecarResolver.ExpectedForkSourceCommit` matches `git rev-parse HEAD:upstream/opencode` from the same parent repo checkout/worktree.
- A fast Runtime test fails with a clear message if those two values drift.
- The test does not initialize/build/run `upstream/opencode` and does not run `opencode.exe`.
- The current stale-pin issue is fixed by updating the resolver pin to `22e515ae8b2b64d766ae2fd198aa0b68eb50c71b` or whatever `git rev-parse HEAD:upstream/opencode` reports at implementation time.
- The fix is committed locally on the task branch and not pushed unless the user explicitly asks to merge/push.

## Implementation Result
- Implementation-time `git rev-parse HEAD:upstream/opencode`: `22e515ae8b2b64d766ae2fd198aa0b68eb50c71b`.
- `OpenCodeRuntimeSidecarResolver.ExpectedForkSourceCommit` now pins that exact commit.
- `SidecarGitlinkMatchesResolverExpectedCommit` compares the parent-recorded gitlink to the resolver pin with no submodule initialization, sidecar build, or sidecar execution.
- No product boundary, public control contract, repo layout, or durable sidecar artifact policy changed in this slice.

## Implementation Notes
- Preferred test location: `tests/OpenCodeAvalonia.Runtime.Tests/`.
- Use the existing repo-root discovery helper pattern in `OpenCodeRuntimeSmokeTests` or a small local equivalent.
- The test can run `git rev-parse HEAD:upstream/opencode` from the discovered repo root and compare trimmed output to `OpenCodeRuntimeSidecarResolver.ExpectedForkSourceCommit`.
- If `git` is unavailable or the repo root cannot be found, fail explicitly rather than silently skipping; this is a source-invariant guard, not a provider/runtime smoke test.
- Keep the test fast and untagged as `Speed=Slow`.

## Suggested Validation
- `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~SidecarGitlinkMatchesResolverExpectedCommit"`
- `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "Risk=RuntimeSidecar&Speed!=Slow"`
- `dotnet build samples/OpenCodeAvalonia.SampleHost/OpenCodeAvalonia.SampleHost.csproj -c Debug -v:minimal` if the task agent wants to prove the current debug sidecar build path still runs after the pin update.

## Done Ledger
| Item | Status | Evidence |
| --- | --- | --- |
| Fix resolver expected commit to current parent gitlink | Complete | `OpenCodeRuntimeSidecarResolver.ExpectedForkSourceCommit` is `22e515ae8b2b64d766ae2fd198aa0b68eb50c71b`, matching `git rev-parse HEAD:upstream/opencode` |
| Add fast gitlink guard test | Complete | `SidecarGitlinkMatchesResolverExpectedCommit` compares the parent gitlink to `ExpectedForkSourceCommit` without initializing/building/running the submodule or sidecar |
| Validate fast guard | Complete | `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~SidecarGitlinkMatchesResolverExpectedCommit"` passed: 1/1 |
| Validate adjacent runtime-sidecar tests | Complete | `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "Risk=RuntimeSidecar&Speed!=Slow"` passed: 3/3 |
| Commit local task branch | Complete | Local task-branch commit `a62e175` includes the resolver pin, guard test, and plan evidence; final handoff records the branch tip |

## Manual Blocker And Bypass Ledger
| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| None | None | None | None | None | Not needed | Clear | Continue |

## Agent Dispatch Prompt
Use this prompt for the implementing agent:

```text
Read AGENTS.md in full first, and reread it in full after every compact, compaction, resume, or context loss. Follow the worktree-first policy exactly: use this thread's assigned exclusive task worktree if one exists, otherwise fetch origin/dev and create a dedicated task worktree under C:\Users\operator\source\repos\worktrees from origin/dev. Do not edit the protected root checkout, another agent's worktree, main, or dev. Do not mutate files outside the assigned repo/worktree boundary.

Task: fix the custom sidecar resolver/gitlink mismatch and add the fast regression guard described in plans/2026-04-28-sidecar-gitlink-guard-test-plan.md.

Context: an earlier agent advanced the parent repo's upstream/opencode gitlink to 22e515ae8b2b64d766ae2fd198aa0b68eb50c71b but left OpenCodeRuntimeSidecarResolver.ExpectedForkCommit pinned to 6946c54e5d8160ecc16620770cd7dfbfd57590b6. The Debug sample-host build correctly creates a sidecar stamped with the current gitlink, then runtime startup rejects it because the resolver pin is stale.

Required work:
1. Verify current location with git rev-parse --show-toplevel, git branch --show-current, and git status --short.
2. Read the current plan file named above plus src/OpenCodeAvalonia.Runtime/OpenCodeRuntimeSidecarResolver.cs and the Runtime test project shape.
3. Determine the current parent-recorded submodule commit with git rev-parse HEAD:upstream/opencode.
4. Update OpenCodeRuntimeSidecarResolver.ExpectedForkCommit to that exact commit.
5. Add a very fast Runtime test that compares git rev-parse HEAD:upstream/opencode to OpenCodeRuntimeSidecarResolver.ExpectedForkSourceCommit and fails with a direct mismatch message. The test must not initialize/build/run the submodule or sidecar.
6. Update the plan done ledger and any required docs if live repo truth changes beyond this narrow fix.
7. Validate with at least dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~SidecarGitlinkMatchesResolverExpectedCommit" and dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "Risk=RuntimeSidecar&Speed!=Slow". If validation cannot run or fails, record the exact state honestly.
8. Commit the completed work locally on the task branch. Do not push the parent task branch unless explicitly instructed.

Manual blocker/bypass ledger must be clear before clean completion wording. If any required external credential, provider, release artifact, root mutation, or out-of-repo write appears necessary, stop and report Blocked instead of bypassing.
```
