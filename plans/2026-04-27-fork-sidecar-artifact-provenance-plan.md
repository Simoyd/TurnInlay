# Fork Sidecar Artifact Provenance Plan

Date: 2026-04-27

## Supersession Note
This remains a useful provenance record for the local Windows x64 fork sidecar artifact. Its resolver-default rows predate the custom-sidecar-only runtime policy and first-RC current-RID scope. Current built-in resolver policy is governed by `docs/decisions/2026-04-27-custom-sidecar-only-runtime-policy.md` and `docs/decisions/2026-04-28-first-rc-current-rid-sidecar-scope.md`.

## Purpose
Produce and prove a real runnable OpenCode sidecar artifact from the fork source currently recorded by OpenCodeAvalonia. The immediate artifact requirement is deterministic availability of the Avalonia integration seams in the executable runtime, especially overflow-compaction replay metadata: `metadata.compaction_replay`, `metadata.compaction_replay_source_message_id`, and existing `metadata.compaction_continue`.

This is an OpenCodeAvalonia write task. The parent task branch is the durable handoff for provenance docs and plan state, while local release-ready binaries may remain under ignored artifact output until publication is explicitly authorized.

## Scope
- Use the task worktree `C:\Users\operator\source\repos\worktrees\OpenCodeAvalonia-sidecar-artifact` on branch `ai/sidecar-artifact`.
- Keep all writes out of the protected root checkout.
- Use only the `upstream/opencode` submodule initialized inside this task worktree.
- Target parent-recorded fork commit `5a259e60eb27d570874a9a44c06c82829b2db093`, described by current repo truth as `avalonia/staged-context-v1.14.24`.
- Do not rely on an ambient `opencode` from `PATH`.
- Stop short of remote release publication unless credentials and explicit authorization are available.

## Current Source Truth
- Parent gitlink points `upstream/opencode` at `5a259e60eb27d570874a9a44c06c82829b2db093`.
- `packages/opencode/package.json` reports version `1.14.24`.
- `git describe --tags --always` currently reports `v1.4.11-250-g5a259e60e`; this fork lineage is documented in parent docs as based on the upstream `v1.14.24` release line despite the local tag description.
- Source implementation evidence is in `packages/opencode/src/session/compaction.ts`, where replayed overflow text parts receive `compaction_replay`, `compaction_replay_source_message_id`, and `source_message_id`, while normal auto-continue parts retain `compaction_continue`.
- Source test evidence is in `packages/opencode/test/session/compaction.test.ts`, including the overflow replay metadata assertion.

## Source-Vs-Artifact Matrix

| Item | Current value | Final value |
| --- | --- | --- |
| Upstream source commit | `5a259e60eb27d570874a9a44c06c82829b2db093` | validated; submodule `git rev-parse HEAD` returned `5a259e60eb27d570874a9a44c06c82829b2db093` |
| Upstream branch/lineage | Parent docs record `avalonia/staged-context-v1.14.24`; submodule checkout is detached at the commit | validated as detached checkout at the parent gitlink; no newer intended fork commit was found in current repo truth |
| Upstream base/tag | `packages/opencode/package.json` version `1.14.24`; `git describe` reports `v1.4.11-250-g5a259e60e` | recorded as fork source version `1.14.24` with local tag-description caveat `v1.4.11-250-g5a259e60e` |
| Parent gitlink | `upstream/opencode` gitlink at `5a259e60eb27d570874a9a44c06c82829b2db093` | unchanged; no gitlink update was needed |
| Resolver default release repository/tag | Historical value: resolver still pointed at official `anomalyco/opencode` / `v1.14.24` when this plan was written | superseded by custom-sidecar-only resolver policy; official sidecars are no longer accepted fallbacks |
| Local artifact path | Not yet produced | `artifacts/opencode-sidecars/1.14.24-avalonia.20260427.1/` plus source build output under `upstream/opencode/packages/opencode/dist/` |
| Asset names | Current RID expected `opencode-windows-x64-baseline.zip` for resolver compatibility; upstream single native build may emit `opencode-windows-x64.zip` | produced `opencode-windows-x64-baseline.zip` and `opencode-windows-x64.zip`; Windows x64 only in this local pass |
| Current RID executable | Not yet produced | `upstream/opencode/packages/opencode/dist/opencode-windows-x64-baseline/bin/opencode.exe`; SHA-256 `CB4FD9661565E0DDCA965147A4D0630773993995E923EFA172BB538D1A85D54E` |
| Current RID archive hash | Not yet produced | `opencode-windows-x64-baseline.zip` SHA-256 `A86D6BB3AE9035745480AC2FF4893462B853E4065C8606F6ACE29FA5CC9294B8`; `opencode-windows-x64.zip` SHA-256 `D2ECC3B568F2B08C87D44EBADBB4B14CF334BEACEEB08FA7C905440B72F2A659` |
| Resolver-ready local path | Not yet produced | `artifacts/opencode-sidecars/1.14.24-avalonia.20260427.1/resolver-root/runtimes/win-x64/native/opencode.exe`; same executable SHA-256 `CB4FD9661565E0DDCA965147A4D0630773993995E923EFA172BB538D1A85D54E` |
| Cache key/version proposal | Existing official cache key is `1.14.24/<rid>`; fork artifact should use a distinct proposal to avoid silent official/fork cache collision | proposed release/cache identity `1.14.24-avalonia.20260427.1/<rid>` if this fork artifact becomes a resolver default; do not reuse official `1.14.24/<rid>` |
| Capability gate/unsupported artifact behavior | Historical value: product code preserved metadata if emitted and fail-closed route-only features when unsupported | current built-in path accepts only custom sidecars; fork-only route features still require selected custom-artifact proof or fail-closed behavior |
| Source validation command | pending | `bun test --timeout 30000 test/session/compaction.test.ts --test-name-pattern "replays the prior user turn on overflow when earlier context exists"` passed: `1 pass`, `47 filtered out` |
| Build command | pending | `OPENCODE_VERSION=1.14.24-avalonia.20260427.1 bun run build --single --baseline --skip-install` passed after dependency hydration with `bun install --frozen-lockfile --ignore-scripts` |
| Direct binary command | pending | absolute-path `opencode.exe --version` returned `1.14.24-avalonia.20260427.1`; `serve --help` displayed headless server options |
| Binary metadata-key proof | pending | compiled `opencode.exe` contains literal `compaction_replay`, `compaction_replay_source_message_id`, and `compaction_continue` strings |
| Live sidecar HTTP command | pending | absolute-path binary served on `127.0.0.1:47832`; `POST /session`, `GET /session/{id}/message`, and `GET /session/{id}/compacted_range?marker=msg_missing` returned successfully |
| OpenCodeAvalonia resolver validation | pending | with `OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT` set to the resolver-ready local artifact root and dev-source launch unset, both live runtime tests `SupportedSidecarArtifactExposesStagedContextRoute` and `SupportedSidecarArtifactInjectsStagedContextIntoNextProviderRequestOnly` passed |
| Publication status | Not authorized | not published; publication is blocked on explicit authorization and credentials/release target decision |

## Validation Strategy
## Validation Results
- `bun --version`: `1.3.13`.
- `bun install`: failed on Windows while running the `tree-sitter-powershell` native rebuild under Bun's isolated `.bun` layout; this matches earlier recorded Windows caveats.
- `bun install --frozen-lockfile --ignore-scripts`: passed and hydrated the workspace sufficiently for the source test and binary build.
- `bun test --timeout 30000 test/session/compaction.test.ts --test-name-pattern "replays the prior user turn on overflow when earlier context exists"`: passed with `1 pass`, `47 filtered out`, proving source-level replay metadata emission.
- `$env:OPENCODE_VERSION='1.14.24-avalonia.20260427.1'; bun run build --single --baseline --skip-install`: passed; upstream build smoke reported both `dist/opencode-windows-x64/bin/opencode --version` and `dist/opencode-windows-x64-baseline/bin/opencode --version` as `1.14.24-avalonia.20260427.1`.
- Absolute-path `opencode.exe --version`: passed with `1.14.24-avalonia.20260427.1`.
- Absolute-path `opencode.exe serve --help`: passed and showed headless server options, proving the produced binary itself is runnable without ambient `PATH` lookup.
- Live sidecar HTTP proof: started the produced baseline binary by absolute path on `127.0.0.1:47832` with isolated XDG/test-home directories; `POST /session`, `GET /session/{id}/message`, and `GET /session/{id}/compacted_range?marker=msg_missing` succeeded.
- Binary metadata-key proof: the compiled executable contains `compaction_replay`, `compaction_replay_source_message_id`, and `compaction_continue`.
- OpenCodeAvalonia live resolver proof: `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~SupportedSidecarArtifactExposesStagedContextRoute"` passed with `OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT` pointing at the resolver-ready artifact root and dev-source launch unset.
- OpenCodeAvalonia live provider proof: `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~SupportedSidecarArtifactInjectsStagedContextIntoNextProviderRequestOnly"` passed with the same resolver-ready artifact root and dev-source launch unset.
- Initial parallel `dotnet build OpenCodeAvalonia.sln` and `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` attempts hit Windows file locks between concurrent MSBuild/test processes. Sequential rerun is the valid result: `dotnet build OpenCodeAvalonia.sln` passed with `0` warnings and `0` errors, then `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` passed with `221` total tests across Core, Runtime, Controls, and SampleHost test assemblies.

## Live Overflow-Compaction Limitation
No full provider-backed overflow compaction replay was completed in this pass. The source-level replay test directly exercises `SessionCompaction.Service.process(...)` and proves the metadata-writing behavior, while the produced binary was proven runnable, route-capable, resolver-launchable, provider-call-capable through the existing live runtime tests, and compiled with the required metadata keys. A real overflow provider reproduction remains blocked on a deterministic live provider/model-limit harness for the packaged binary path; this pass must not be cited as proof that a live provider overflow run emitted replay metadata end to end.

## Publication Steps
Publication was not attempted because no explicit authorization or target release repository/tag was provided. If authorized later, use a fork-specific tag and cache identity rather than official `v1.14.24`, for example:

```powershell
gh release create v1.14.24-avalonia.20260427.1 `
  "artifacts/opencode-sidecars/1.14.24-avalonia.20260427.1/opencode-windows-x64-baseline.zip" `
  "artifacts/opencode-sidecars/1.14.24-avalonia.20260427.1/opencode-windows-x64.zip" `
  --repo Simoyd/opencode `
  --title "OpenCode Avalonia sidecar 1.14.24-avalonia.20260427.1" `
  --notes "Built from 5a259e60eb27d570874a9a44c06c82829b2db093 with Avalonia integration seams including compaction replay metadata."
```

OpenCodeAvalonia should only update `OpenCodeRuntimeSidecarResolver` to this fork release after the release exists, the required RID matrix decision is made, and the resolver cache key moves away from official `1.14.24/<rid>`.

## Done Ledger

| Status | Owner | File scope | Deliverable | Verification | Blocker | Done when |
| --- | --- | --- | --- | --- | --- | --- |
| complete | coordinating agent | task worktree | Create exclusive task worktree from latest `origin/dev` | `git rev-parse`, branch, status | none | all work is inside the task worktree |
| complete | coordinating agent | `upstream/opencode` | Initialize submodule at parent-recorded fork commit | `git rev-parse HEAD` in submodule | none | checkout matches gitlink |
| complete | coordinating agent | `upstream/opencode` | Prove source emits replay metadata | focused Bun compaction test passed | none | source test passes or blocker is recorded |
| complete | coordinating agent | `upstream/opencode` and ignored `artifacts/` | Build runnable current-RID sidecar artifact | build output, direct binary run, SHA-256 | none | executable and archive exist |
| complete with limitation | coordinating agent | produced binary | Validate live sidecar runtime behavior | absolute-path binary commands, HTTP route smoke, binary metadata-key proof, and OpenCodeAvalonia resolver/provider tests passed | full live overflow provider reproduction remains blocked by missing deterministic provider/model-limit harness | live artifact path is proven runnable and limitations are explicit |
| complete | coordinating agent | docs/plans | Record final provenance and resolver posture | source-vs-artifact matrix, current-state/control-contract/repo-map/incomplete-work docs updated | none | docs reflect artifact posture without overclaiming publication |
| pending | coordinating agent | parent repo | Commit parent task branch locally | `git status`, `git log -1` | unsafe unrelated changes | branch commit is the handoff surface |

## Publication Notes
Remote publication is not part of this task unless explicitly authorized. If publication is blocked by credentials or authorization, final handoff must include the exact intended archive names and publish command, but must not claim a remote release exists.
