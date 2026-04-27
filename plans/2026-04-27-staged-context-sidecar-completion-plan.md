# Staged Context Sidecar Completion Plan

Date: 2026-04-27

## Status
- Status: implementation complete; final local task-branch commit pending at the time this plan text was updated
- Owner: implementation agent thread in `C:\Users\operator\source\repos\worktrees\OpenCodeAvalonia-staged-context-default-sidecar`
- Branch: `ai/staged-context-default-sidecar`
- Scope: make `Stage hidden context` work through the normal OpenCodeAvalonia runtime launch path without `OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT`

## User Requirement
The required feature is not complete until the sample host and reusable control can stage hidden provider-only context through the default runnable OpenCodeAvalonia sidecar path. The operator must be able to run the normal sample/control path from a clean checkout and click `Stage hidden context` without setting `OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT`, without relying on ambient `opencode` from `PATH`, and without launching repo-local upstream source manually.

The already-captured behavioral requirement remains unchanged:

- Stage generated context bytes provider-side for the next manual prompt.
- Do not edit the composer draft.
- Do not submit a prompt from the button.
- Do not fabricate transcript, diagnostic, `Working`, or `Compacted` facts.
- Show pending staged context only through honest status/footer state after a real route call succeeds.
- Prove the next visible prompt sends the hidden context to the provider once and then consumes it.

## Current Resolution
- OpenCodeAvalonia source calls `POST /session/{SessionId}/context/stage`.
- The `upstream/opencode` source seam exists at staged-context commit `c130b40e08d244b68303c85526c546d5f66916f4`.
- The Windows x64 route-containing sidecar was rebuilt from that source and packaged as `src/OpenCodeAvalonia.Runtime/runtimes/win-x64/native/opencode-windows-x64-baseline.zip`.
- `OpenCodeRuntimeSidecarResolver` now resolves app-local packaged archives from `runtimes/<rid>/native` before downloading release-cache assets, extracts them into an archive-hash cache key, and does not require `OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT`.
- The live route and provider-once staged-context tests now explicitly unset `OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT`, disable dev-source launch, poison ambient `PATH`, and assert the resolved runtime came from the app-local archive path.
- Official external `anomalyco/opencode` `v1.14.24` assets still do not contain the staged-context route; the supported default path for this repo on Windows x64 is the checked-in app-local archive.

## Non-Negotiable Completion Gate
Do not report this work as complete unless all of these are true:

- The default OpenCodeAvalonia runtime launch path resolves a route-containing sidecar artifact with no `OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT` set.
- The proof disables dev-source launch with `OPENCODE_AVALONIA_ENABLE_DEV_SOURCE_LAUNCH=0` or an unset value.
- The proof poisons or otherwise rules out ambient `PATH` `opencode` usage.
- A live route test proves `StageContextAsync` succeeds through the default resolver path.
- A live provider-capture test proves the staged sentinel appears in the next provider request exactly once.
- The composer remains unchanged and no prompt/transcript/diagnostic/compaction facts are fabricated by the staging button.
- Durable docs record the exact sidecar artifact provenance and validation command.
- The parent OpenCodeAvalonia task branch commits the runtime/source/docs/test changes.

If any of those cannot be satisfied, the final state is `Incomplete` or `Blocked`, not `Complete`.

## Source-Vs-Artifact Matrix

| Item | Final value |
| --- | --- |
| Upstream source commit | `c130b40e08d244b68303c85526c546d5f66916f4` |
| Upstream base tag/release | Official OpenCode `v1.14.24` source line, ported from `da6683fedcbb57a36c4ba54ba5ad00dd8bc2da65` |
| Parent gitlink | `upstream/opencode` recorded at `c130b40e08d244b68303c85526c546d5f66916f4` |
| Sidecar artifact intake path | App-local packaged archive: `src/OpenCodeAvalonia.Runtime/runtimes/win-x64/native/opencode-windows-x64-baseline.zip`; copied to build output under `runtimes/win-x64/native` |
| Current RID artifact | Built current RID `win-x64` baseline sidecar from `upstream/opencode/packages/opencode` with `OPENCODE_VERSION=1.14.24`, `OPENCODE_CHANNEL=latest`, `bun run build --single --baseline --skip-embed-web-ui`; source executable path `upstream/opencode/packages/opencode/dist/opencode-windows-x64-baseline/bin/opencode.exe` |
| Current RID executable SHA-256 | `9AB0AB13478493266DDC6258D76F6A014413680165D10BAAF9B03DD98E74D5DB` |
| App-local archive SHA-256 | `DABD8B75813C3416A46708661B785637BECBE7B3E53FC2EB104EF393B7350ECD` |
| Runtime cache key | App-local archives extract under `OPENCODE_AVALONIA_RUNTIME_CACHE_ROOT` or local app data at `app-local/1.14.24/win-x64/dabd8b75813c3416/opencode.exe`; the hash prefix prevents stale official-cache reuse |
| Unsupported-artifact behavior | Route-missing artifacts still fail closed: `SupportsStagedContext` remains false until route calls succeed, and missing route calls throw `NotSupportedException` without draft mutation, prompt submission, or fake transcript facts |
| Default-path live route validation | `dotnet test tests\OpenCodeAvalonia.Runtime.Tests\OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~SupportedSidecarArtifactExposesStagedContextRoute"` with `OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT` unset by the test, dev-source launch disabled, and ambient `PATH` poisoned |
| Default-path live provider validation | `dotnet test tests\OpenCodeAvalonia.Runtime.Tests\OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~SupportedSidecarArtifactInjectsStagedContextIntoNextProviderRequestOnly"` with `OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT` unset by the test, dev-source launch disabled, and ambient `PATH` poisoned |

## Implementation Tracks

### Track 1: Reconfirm Source And Build Artifact
- In the implementing task worktree, initialize/update `upstream/opencode` to the route-containing commit recorded by the parent gitlink.
- Verify the staged-context route and prompt injection source by grep/read, not by assumption.
- Build the sidecar artifact for the current RID from that source.
- Compute and record the artifact SHA-256.
- If rebuilding on Windows requires known symlink or Bun workarounds, document the exact commands and do not commit temporary workaround files.

### Track 2: Intake The Artifact Into The Default Resolver Path
Preferred completion path:

- Publish or otherwise provide a route-containing sidecar release artifact and update `OpenCodeRuntimeSidecarResolver` to resolve that repository/tag by default.

Acceptable local completion path if release publication is unavailable in the current task:

- Place the route-containing sidecar into an app-local path that `OpenCodeRuntimeSidecarResolver` already checks by default, such as `runtimes/<rid>/native/<opencode executable>` in the built output or repository packaging path, and ensure normal sample/runtime startup resolves that artifact without `OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT`.

Not acceptable:

- Requiring `OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT`.
- Requiring `OPENCODE_AVALONIA_ENABLE_DEV_SOURCE_LAUNCH=1`.
- Relying on ambient `opencode` from `PATH`.
- Only documenting that the official sidecar is unsupported.
- Only validating fake-server tests, source tests, or Bun tests.

### Track 3: Convert Live Tests From Override Proof To Default-Path Proof
- Keep override-specific tests only if useful, but add or change tests so the decisive staged-context route/provider proof runs against the default resolver path with `OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT` unset.
- Ensure the live test asserts the resolved sidecar comes from the selected default artifact path, not from `PATH`, not from the repo-local source fallback, and not from the override env var.
- Preserve provider-capture proof that the hidden sentinel appears in the next provider request and not the second request.

### Track 4: Operator UX Sanity
- Verify the sample button still calls `OpenCodeControl.StageContextAsync(...)` only.
- Verify successful staging shows status/footer staged-context state.
- Verify unsupported failures remain clear if a route-missing artifact is intentionally tested.
- Do not add draft injection, no-reply prompts, fake diagnostics, fake compaction, or fake transcript rows.

### Track 5: Docs And Handoff
- Update `docs/architecture/current-state.md` to replace the current override-only truth with the new default artifact truth.
- Update `docs/reference/control-contract.md` so `StageContextAsync` describes the final supported sidecar path accurately.
- Update `docs/architecture/repo-map.md` if artifact paths or plan references change.
- Update this plan's matrix and validation results.
- Commit all parent repo changes to the task branch.

## Validation Plan
Minimum required validation before any clean completion wording:

- `dotnet build OpenCodeAvalonia.sln`
- `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"`
- `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~SupportedSidecarArtifactExposesStagedContextRoute"` with `OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT` unset and dev-source launch disabled/unset
- `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~SupportedSidecarArtifactInjectsStagedContextIntoNextProviderRequestOnly"` with `OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT` unset and dev-source launch disabled/unset
- Targeted sample-host staging/footer tests after any UI/status change

If a validation command fails, fix and rerun it by exact test name. If a command cannot be run, record `not run`, `blocked`, `timed out`, or `failed` honestly.

## Validation Results
- `dotnet build OpenCodeAvalonia.sln`: passed, `0` warnings, `0` errors.
- `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"`: passed, `218` tests across Core, Runtime, Controls, and SampleHost fast suites.
- `dotnet test tests\OpenCodeAvalonia.Runtime.Tests\OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~SupportedSidecarArtifactExposesStagedContextRoute|FullyQualifiedName~SupportedSidecarArtifactInjectsStagedContextIntoNextProviderRequestOnly"`: passed, `2` tests, default app-local archive path, `OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT` unset, dev-source launch disabled, ambient `PATH` poisoned.
- `dotnet test tests\OpenCodeAvalonia.SampleHost.Tests\OpenCodeAvalonia.SampleHost.Tests.csproj --filter "FullyQualifiedName~SampleHostStagesHiddenContextWithoutSubmittingPromptOrEditingComposer|FullyQualifiedName~SampleHostReportsUnsupportedHiddenContextWithoutSubmittingPrompt"`: passed, `2` tests.
- Upstream source verification: parent gitlink and initialized `upstream/opencode` checkout are at `c130b40e08d244b68303c85526c546d5f66916f4`; source read confirmed `POST`, `GET`, and `DELETE /session/:sessionID/context/stage` plus `injectAndConsume` before provider message conversion.
- Build caveat: `bun install --frozen-lockfile --ignore-scripts` still reported the known Windows `ENAMETOOLONG` symlink issue for `@babel/helper-create-class-features-plugin@7.28.6`, but the focused sidecar build succeeded and the upstream working tree was restored clean afterward.

## Done Ledger
| Status | Owner | File scope | Deliverable | Verification | Blocker | Done when |
| --- | --- | --- | --- | --- | --- | --- |
| completed | implementation agent | task worktree | Verify worktree, submodule, and current source state | `git rev-parse`, branch, status, submodule status, source read | none | route source and parent gitlink are known |
| completed | implementation agent | `upstream/opencode` and artifact output | Build route-containing current-RID sidecar | build output plus SHA-256 | none; known Bun install warning documented | runnable artifact exists |
| completed | implementation agent | runtime resolver/artifact packaging | Make default resolver path use route-containing artifact with no override env var | resolver assertion in live test | release publication not used; app-local packaging selected | normal launch path resolves route-containing artifact |
| completed | implementation agent | runtime tests | Default-path live route proof | live route test with override unset | none | stage call succeeds and status updates |
| completed | implementation agent | runtime tests | Default-path live provider-once proof | provider-capture test with override unset | none | hidden sentinel appears once |
| completed | implementation agent | sample/control | Preserve button semantics and visible success status | targeted sample-host tests | none | no composer mutation or fake facts |
| completed | implementation agent | docs/plans | Record final matrix, docs, and validation | doc diff review | none | docs no longer overclaim or underclaim |
| pending | implementation agent | parent repo | Commit finished work locally | `git status`, `git log -1` | unsafe/unrelated changes | task branch contains complete handoff commit |

## Prompt For Implementation Agent
Use the prompt below verbatim for the implementation agent.

```text
Read AGENTS.md first and follow the worktree-first workflow. Create or use this thread's exclusive OpenCodeAvalonia task worktree under C:\Users\operator\source\repos\worktrees from latest origin/dev; do not edit the protected root checkout, another worktree, main, or dev.

Your task is to finish the staged hidden context sidecar work. This is not complete until the normal OpenCodeAvalonia runtime launch path uses a route-containing sidecar artifact by default, with no OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT, no ambient PATH opencode, and no dev-source launch requirement.

Read these authorities before changing code:
- AGENTS.md
- docs/architecture/current-state.md
- docs/reference/control-contract.md
- docs/decisions/2026-04-27-upstream-runtime-artifact-intake-gate.md
- docs/playbooks/test-selection.md
- plans/2026-04-27-context-byte-injection-real-implementation-plan.md
- plans/2026-04-27-staged-context-sidecar-completion-plan.md

Implement end-to-end:
- Verify the parent gitlink and upstream/opencode checkout are at the route-containing staged-context source commit, expected c130b40e08d244b68303c85526c546d5f66916f4 unless you intentionally rebase and document the new commit.
- Verify the upstream source contains POST/GET/DELETE /session/:sessionID/context/stage and prompt-loop injection before provider message conversion.
- Build or obtain a route-containing sidecar artifact from that source for the current RID.
- Intake that artifact into the default OpenCodeAvalonia runtime path. Preferred: update the resolver to a published route-containing release repository/tag. If publication is unavailable, use an app-local packaged artifact path that OpenCodeRuntimeSidecarResolver resolves by default from a clean checkout/build. Do not require OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT. Do not require OPENCODE_AVALONIA_ENABLE_DEV_SOURCE_LAUNCH=1. Do not rely on PATH opencode.
- Update or add runtime tests so SupportedSidecarArtifactExposesStagedContextRoute and SupportedSidecarArtifactInjectsStagedContextIntoNextProviderRequestOnly prove the default resolver path with OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT unset and dev-source launch disabled/unset.
- Preserve the sample/control semantics: the Stage hidden context button must call StageContextAsync only, must not edit the composer, must not submit a prompt, and must not fabricate transcript, diagnostic, Working, or Compacted facts.
- Update docs and plans with the final source-vs-artifact matrix, exact artifact path/repository/tag, SHA-256, cache key or app-local behavior, and validation commands.
- Validate with dotnet build OpenCodeAvalonia.sln, dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow", the two default-path live staged-context RuntimeSidecar tests, and targeted sample-host staging tests. Use wide timeouts per docs/playbooks/test-selection.md.
- Commit the completed parent repo work locally to the task branch. Do not push unless explicitly asked.

Completion gate: do not say complete, done, no problems, or equivalent unless the default runnable app path works from a clean checkout/build with no OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT and the provider-capture test proves the hidden staged context reaches the next provider request exactly once. If release publication, binary artifact intake, validation, or safe commit is blocked, report Blocked or Incomplete and name the exact remaining work.
```
