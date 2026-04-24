# 2026-04-24 OpenCode 1.14.24 Runtime Bump Plan

## Status
Completed

## Why This Plan Exists
The built-in runtime sidecar and repo-local upstream reference checkout need to move from OpenCode `1.14.22` to the released OpenCode `1.14.24` baseline.

## Scope
- Check out `upstream/opencode` at the OpenCode `v1.14.24` release commit.
- Pin `OpenCodeAvalonia.Runtime` sidecar resolution to release `v1.14.24`.
- Verify the GitHub release exposes the runtime assets used by the locked RID matrix.
- Record any relevant model-catalog or Codex allow-list findings that affect current repo truth.

## Assumptions And Unknowns
- GitHub release `v1.14.24` is the requested target, not current upstream development head.
- The existing locked RID asset names remain valid for `v1.14.24`.
- The local submodule URL remains `https://github.com/Simoyd/opencode.git`; the fork remote can fetch the target release commit by SHA.
- Exact `1.14.24` does not include `gpt-5.5` or `gpt-5-5` in the inspected source checkout.

## Findings
- GitHub release `v1.14.24` exists and exposes the expected runtime assets, including `opencode-windows-x64-baseline.zip`, `opencode-windows-arm64.zip`, `opencode-linux-x64-baseline.tar.gz`, `opencode-linux-arm64.tar.gz`, `opencode-darwin-x64-baseline.zip`, and `opencode-darwin-arm64.zip`.
- `upstream/opencode/packages/opencode/package.json` at `da6683fed` reports version `1.14.24`.
- The fork remote does not advertise a `v1.14.24` tag, but it can fetch the release commit `da6683fed` by SHA, matching the prior submodule fetch pattern.
- The `1.14.24` source snapshot does not contain `gpt-5.5` or `gpt-5-5`; the Codex plugin allow-list remains `gpt-5.1-codex`, `gpt-5.1-codex-max`, `gpt-5.1-codex-mini`, `gpt-5.2-codex`, `gpt-5.3-codex`, `gpt-5.4`, and `gpt-5.4-mini`.

## Work Board
- [x] status: done | owner: current task-worktree agent | file scope: `upstream/opencode` | deliverable: checkout release commit for `v1.14.24` | verification: submodule package version and detached HEAD match release | blocker: none | done-when: local upstream checkout matches requested release commit
- [x] status: done | owner: current task-worktree agent | file scope: `src/OpenCodeAvalonia.Runtime/OpenCodeRuntimeSidecarResolver.cs` | deliverable: sidecar pin bumped to `1.14.24` | verification: release asset check plus build/test | blocker: none | done-when: runtime downloads `v1.14.24` assets by default
- [x] status: done | owner: current task-worktree agent | file scope: docs | deliverable: current repo truth records the runtime bump and release findings | verification: docs reviewed | blocker: none | done-when: future agents know the current OpenCode release pin

## Validation Results
- `gh release view v1.14.24 --repo anomalyco/opencode --json tagName,name,assets` confirmed the release and expected asset names exist.
- `dotnet build OpenCodeAvalonia.sln` passed.
- `dotnet test OpenCodeAvalonia.sln` passed.

## Residual Risk
- The local submodule URL still points at `Simoyd/opencode`, whose refs do not advertise `v1.14.24`; the target commit is fetchable by SHA from that fork URL and was checked out successfully.
