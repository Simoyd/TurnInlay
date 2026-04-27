# One-Step Dev Sidecar Workflow Lock Plan

Date: 2026-04-27

## Purpose
Lock the repository philosophy that the custom OpenCode sidecar is part of the local development stack, not a manual packaging/release afterthought. A developer should be able to clone the repo, have the required build tools installed, run the sample host with `dotnet run`, and have the build produce or refresh the sidecar needed by the app when it is missing or stale.

This plan records the doc-only decision lock. It intentionally does not implement the MSBuild/script integration yet.

## User Direction
- Prefer one-step `dotnet run --project samples/OpenCodeAvalonia.SampleHost` for the dev/sample app.
- Use smart caching so the sidecar is not rebuilt unnecessarily.
- If required build tools are missing, fail the whole build loudly.
- Do not implement the build integration in this pass.

## Decision Summary
The durable decision lives in `docs/decisions/2026-04-27-one-step-dev-sidecar-workflow.md`.

Locked principles:
- The sample/debug host dev path should build or refresh the fork sidecar automatically before run when required.
- The cache/stamp must be based on source commit, RID, version or dev identity, build script inputs, and lockfile/dependency inputs rather than timestamps alone.
- Missing Bun/native build tools are build failures, not reasons to fall back silently.
- Ambient `opencode` from `PATH` remains forbidden.
- Release publication and default remote resolver adoption remain separate artifact-intake concerns.

## Done Ledger

| Status | Owner | File scope | Deliverable | Verification | Blocker | Done when |
| --- | --- | --- | --- | --- | --- | --- |
| complete | coordinating agent | task worktree | Create exclusive worktree from latest `origin/dev` | `git rev-parse`, branch, status | none | all writes are isolated from root checkout |
| complete | coordinating agent | current docs | Inspect current runtime artifact posture | read current-state, repo-map, artifact-intake decision, fork artifact plan | none | decision is grounded in current truth |
| complete | coordinating agent | `docs/decisions` | Lock one-step dev sidecar workflow philosophy | decision record added | none | future agents have durable policy |
| complete | coordinating agent | `docs/architecture`, `AGENTS.md` | Cross-link live repo truth and wayfinding | doc updates | none | repo truth points at the decision |
| complete | coordinating agent | parent repo | Commit doc-only handoff | `git status`, `git log -1` | none | task branch has local commit |

## Validation
This is a doc-only lock. No code, project files, build scripts, or runtime behavior changed in this pass. Validation is limited to diff review, git status, and post-commit status/log verification.

## Out Of Scope
- Implementing the MSBuild pre-build target.
- Adding the sidecar build/cache script.
- Repointing the runtime resolver.
- Publishing fork sidecar artifacts.
