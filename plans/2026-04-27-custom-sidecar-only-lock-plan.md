# Custom Sidecar Only Lock Plan

Date: 2026-04-27

## Purpose
- Lock the development and built-in runtime workflow so OpenCodeAvalonia never silently uses the official `anomalyco/opencode` sidecar again.
- Make the custom fork sidecar the only supported built-in sidecar path, with fail-closed behavior when no valid custom artifact is available.
- Preserve the explicit source-development lane only as an opt-in custom fork source mode, not as an official sidecar fallback.

## Assigned Worktree
- Worktree: `C:\Users\operator\source\repos\worktrees\OpenCodeAvalonia-custom-sidecar-only`
- Branch: `ai/custom-sidecar-only`
- Base: `origin/dev` at task creation.

## Six-Agent Review Summary
- Docs policy review found official-sidecar language in `AGENTS.md`, `current-state.md`, `control-contract.md`, `repo-map.md`, `README.md`, and decision records.
- Resolver review found official download/cache fallback, path-only executable acceptance, no version check, no stamp check, and a potential external-endpoint bypass.
- Build review found strong dev stamp generation but no runtime consumption, permissive fallback executable discovery, and no `--version` assertion in the ensure script.
- Tests review found existing slow tests that validate official asset reachability and official cached sidecar behavior.
- Upstream artifact review found the parent can enforce source gitlink/stamp/dev artifact provenance now, while remote custom release publication and multi-RID release matrix remain blocked.
- Host/UX review found startup evidence is not surfaced enough and error wording still points operators toward non-custom paths.

## Lock Barriers
1. Runtime resolver constants must identify the custom fork artifact line, not official `anomalyco/opencode`.
2. Runtime resolver must not download official sidecars or use official cache keys.
3. Override and app-local executable candidates must pass a custom `opencode --version` identity check before launch.
4. Official exact version `1.14.24` must be rejected even if present in override, app-local, or cache-shaped paths.
5. App-local dev stamps must be checked when present, including RID, executable hash, custom version, and parent/upstream gitlink.
6. The sample-host ensure script must run the built binary by absolute path and require the custom version before copying.
7. The ensure script must copy only the exact current-RID build output, not a recursive first-match fallback.
8. Startup errors must say custom sidecar resolution failed and official sidecars are unsupported.
9. Tests must prove official sidecars are rejected and custom app-local sidecars are accepted.
10. Docs must state the custom sidecar-only policy and preserve older official-sidecar records as historical/superseded.

## Assumptions And Limits
- The current ready workflow is the sample/debug app-local sidecar built from the repo-recorded fork by `dotnet run --project samples/OpenCodeAvalonia.SampleHost`.
- A remote custom release and multi-RID release matrix are still not published in this task; the runtime must fail closed instead of downloading official sidecars when app-local or override custom artifacts are absent.
- `OpenCodeRuntimeConfiguration.ServerEndpoint` is a host-supplied external server escape hatch, not a sidecar resolver fallback. It should not be used by this repo's sample/default path to bypass sidecar identity checks.

## Done Ledger

| Status | Owner | File scope | Deliverable | Verification | Blocker | Done when |
| --- | --- | --- | --- | --- | --- | --- |
| complete | coordinating agent | task worktree | Create exclusive worktree from `origin/dev` | `git rev-parse`, branch, status | none | all writes happen in the task worktree |
| complete | six research agents | docs/runtime/build/tests/upstream/UX | Review custom-sidecar lock barriers | six agent result summaries | none | findings are synthesized in this plan |
| complete | coordinating agent | runtime/scripts/tests/docs | Implement custom-sidecar-only barriers | targeted tests and build passed | none | official fallback is removed and validated |
| complete | coordinating agent | durable docs | Reconcile policy and current repo truth | doc diff review | none | docs no longer present official sidecar as supported default |
| complete | coordinating agent | validation | Run targeted runtime/script tests, build, and fast suite or record blockers | command output below | none | validation state is explicit |
| pending | coordinating agent | task branch | Commit completed task branch locally | `git status`, `git log -1` | unsafe changes if found | commit is the handoff surface |

## Validation Plan
- Targeted runtime tests for custom sidecar identity and official rejection.
- Script validation for `ensure-opencode-dev-sidecar.ps1` if toolchain/submodule initialization is available in the task worktree.
- `dotnet build OpenCodeAvalonia.sln`.
- `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"`.
- `Risk=RuntimeSidecar` where practical; live provider/remote release proof remains limited by artifact publication and provider harness availability.

## Validation Results
- `dotnet build OpenCodeAvalonia.sln`: passed with `0` warnings and `0` errors; the sample-host Debug build initialized/built the repo-recorded fork sidecar, validated `--version` as `1.14.24-avalonia.dev`, wrote the dev stamp, and copied the app-local sidecar.
- `dotnet test tests\OpenCodeAvalonia.Runtime.Tests\OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~OfficialSidecarVersionIsRejectedByIdentityGate|FullyQualifiedName~ResolverFailsClosedWhenNoCustomSidecarIsAvailable|FullyQualifiedName~CurrentRidUsesForkReleaseMetadata"`: passed with `3` equivalent sidecar identity/current-RID metadata tests; the metadata test was later renamed during Wave 3 cleanup to avoid implying first-RC full-matrix support.
- `$env:OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT="...\samples\OpenCodeAvalonia.SampleHost\bin\Debug\net8.0"; dotnet test tests\OpenCodeAvalonia.Runtime.Tests\OpenCodeAvalonia.Runtime.Tests.csproj --filter "Risk=RuntimeSidecar"`: passed after fixing expected description text, with `7` tests.
- `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"`: passed with Core `10`, Runtime `75`, SampleHost `11`, and Controls `127` tests.
- A remote published custom release and full provider-backed overflow reproduction remain out of scope for this lock pass; the default behavior is fail-closed without a valid custom sidecar.
