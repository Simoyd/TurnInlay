# 2026-04-23 OpenCode 1.14.22 Runtime Bump Plan

## Status
Completed

## Why This Plan Exists
The sample/runtime model catalog needed to be checked against the newly released OpenCode `1.14.22` runtime rather than the older `1.14.20` sidecar pin.

## Scope
- Abort the attempted merge from upstream `dev` because the requested target is the released `1.14.22` commit, not current development head.
- Check out `upstream/opencode` at release commit `eb7555d3c` (`sync release versions for v1.14.22`).
- Pin `OpenCodeAvalonia.Runtime` sidecar resolution to release `v1.14.22`.
- Verify the GitHub release exposes the runtime assets used by the locked RID matrix.
- Record whether the release model catalog contains `gpt-5.5`.

## Findings
- GitHub release `v1.14.22` exists and exposes the expected runtime assets, including `opencode-windows-x64-baseline.zip` and the other matrix assets used by `OpenCodeRuntimeSidecarResolver`.
- `upstream/opencode/packages/opencode/package.json` at `eb7555d3c` reports version `1.14.22`.
- The `1.14.22` release model snapshot does not contain `gpt-5.5` or `gpt-5-5`.
- The `1.14.22` Codex plugin allow-list includes `gpt-5.1-codex`, `gpt-5.1-codex-max`, `gpt-5.1-codex-mini`, `gpt-5.2`, `gpt-5.2-codex`, `gpt-5.3-codex`, `gpt-5.4`, and `gpt-5.4-mini`, but not `gpt-5.5`.

## Work Board
- [x] status: done | owner: root implementation agent | file scope: `upstream/opencode` | deliverable: checkout release commit `eb7555d3c` | verification: `git status --short --branch` in nested repo shows detached HEAD | blocker: none | done-when: local upstream checkout matches requested release commit
- [x] status: done | owner: root implementation agent | file scope: `src/OpenCodeAvalonia.Runtime/OpenCodeRuntimeSidecarResolver.cs` | deliverable: sidecar pin bumped to `1.14.22` | verification: build/test plus release asset check | blocker: none | done-when: runtime downloads `v1.14.22` assets by default
- [x] status: done | owner: root implementation agent | file scope: docs | deliverable: current repo truth records the runtime bump and model-catalog finding | verification: docs reviewed | blocker: none | done-when: future agents know why `gpt-5.5` is still absent under exact `1.14.22`

## Validation Results
- `gh release view v1.14.22 --repo anomalyco/opencode --json tagName,name,assets` confirmed release assets exist.
- Build/test results are recorded in the final response for this turn.

## Residual Risk
- If `gpt-5.5` is expected, it is not in exact upstream OpenCode `1.14.22`; exposing it would require a newer upstream commit, a fork-local provider catalog patch, or a runtime/model refresh path outside this exact release pin.
