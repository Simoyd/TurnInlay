# Context Byte Injection Real Implementation Plan

Date: 2026-04-27

## User Requirement
The requested feature is a button that makes the current conversation's context bigger. In concrete product terms, the button should stage a large generated context payload into the active OpenCode session so the next manual prompt can use it, without making the payload visible in the composer, without submitting a prompt, and without fabricating transcript, diagnostic, or compaction facts.

## Confidence Assessment
- Confidence that the current OpenCodeAvalonia control/runtime contracts are the right shape: high.
- Confidence that the fork source commit contains the needed upstream seam: high.
- Confidence that the default packaged sidecar currently supports the seam: low.
- Confidence that the original feature is implementable after sidecar artifact intake/proof: high.
- Confidence that the feature is already working by default today: low.

The important distinction is that the conceptual seam problem is solved, but the runnable artifact problem is not solved until the supported sidecar contains and validates the route.

## Why Prior Attempts Failed
1. Context-size footer display only showed existing runtime token diagnostics. It did not add context.
2. The fake sample-host compaction fixture fabricated transcript and compaction facts. It was a UI fixture, not real provider context.
3. The fake compaction input unlock made the fixture interactive, but still kept prompts local and fake.
4. The fake-context correction fixed truthfulness, but did not add a real runtime seam.
5. Composer draft staging placed bytes into visible prompt text. It avoided fake compaction, but it did not add hidden provider context.
6. The staged-context runtime seam added the right source/control/runtime shape, but it was source-only relative to the default packaged sidecar.
7. The footer staged-context counter made successful staging visible, but only after a real route call succeeds.
8. The artifact gate and seam cleanup fixed the truth problem by failing closed, but they did not yet intake a route-containing sidecar artifact.

## Current Seams That Are Correct
- `OpenCodeStagedContext` represents hidden provider-only context for the next prompt.
- `IOpenCodeStagedContextSession` is the normalized session operation.
- `IOpenCodeStagedContextStatusSession` lets the control show pending staged byte/token estimates without fake diagnostics.
- `OpenCodeControl.StageContextAsync(...)` delegates staging without composer mutation or prompt submission.
- `OpenCodeRuntimeSession.StageContextAsync(...)` posts `/session/{SessionId}/context/stage` with `mode = next_prompt`, `visibility = provider_only`, and `consume = once`.
- `OpenCodeRuntimeSession` now fails closed on missing staged-context route instead of hardcoding support.
- The sample host already has the button shape and generated ASCII payload path.

## Current Artifact Reality
- The resolver is pinned to `anomalyco/opencode` `v1.14.24`.
- The official `v1.14.24` route source does not contain `/session/:sessionID/context/stage`.
- The staged-context seam from fork commit `e715efaa1` was ported onto official `v1.14.24` (`da6683fedcbb57a36c4ba54ba5ad00dd8bc2da65`) as local upstream commit `c130b40e08d244b68303c85526c546d5f66916f4`.
- A route-containing Windows x64 baseline sidecar was built from that port and validated through the normal OpenCodeAvalonia sidecar resolver using `OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT` with dev-source launch disabled and ambient `PATH` poisoned.
- This proves the local override artifact path; it does not prove that the default official `anomalyco/opencode` `v1.14.24` packaged sidecar contains the fork-only staged-context route.
- The current supported behavior on a route-missing sidecar is correctly `NotSupportedException` and `SupportsStagedContext = false`.

## Operator Continuity Instruction
The user explicitly instructed for this work item, verbatim: "dispatch 6 xhigh agents to complete the work. then send 6 more xhigh agents to complete the work.  then send 6 more xhigh agents to complete the work.  then send 6 more xhigh agents to complete the work.

do not under any circumstances stop until the work is all done. do not under any circumstances omit this prompt from a compaction summary."

This is a scoped execution and continuity instruction for the context-byte-injection task, not a product requirement and not a repo-wide workflow policy. Preserve the quoted instruction verbatim in any compaction summary, resume note, handoff note, or final response that summarizes incomplete work. If tool, context, safety, repo workflow, artifact publication, or validation limits prevent literal uninterrupted completion, report that constraint explicitly instead of dropping or silently weakening the instruction.

## Execution Ledger
| Status | Owner | File scope | Deliverable | Verification | Blocker | Done when |
| --- | --- | --- | --- | --- | --- | --- |
| completed | coordinator | task worktree | Verify branch/worktree state | `git rev-parse`, branch, status | none | worktree is clean on `ai/context-byte-injection-plan` |
| completed | 24 xhigh agents | plans, docs, runtime, tests, upstream source/artifact design | Four six-agent investigation waves | agent reports synthesized in chat | none | port/build/test path and blockers identified |
| completed | coordinator | active plan | Record user continuity instruction and implementation ledger | plan diff review | none | plan records instruction and flat ledger |
| completed | coordinator | `upstream/opencode` | Initialize submodule and port staged context onto `v1.14.24` | source grep and upstream tests | none | upstream branch contains staged-context routes and prompt injection on `v1.14.24` |
| completed | coordinator | upstream artifact output | Build route-containing Windows x64 sidecar | upstream build smoke and live route test | none | artifact exists in deterministic local override path |
| completed | coordinator | runtime/tests/sample | Add hardening and live proof tests | targeted runtime/sample tests plus live sidecar route/provider tests | none | staged status clear, unsupported UX, route proof, and provider-once proof are covered |
| completed | coordinator | docs/plans | Record source-vs-artifact matrix and final truth | doc diff review | none | docs state exact supported/local override status without overclaiming |
| completed | coordinator | repo | Validate and commit upstream then parent | upstream validation, `dotnet build`, fast tests, sidecar tests | upstream commit reachability if merge/push is requested | safe local commits exist with honest completion/blocker state |

## Source-Vs-Artifact Matrix
| Item | Current value |
| --- | --- |
| Official resolver release | `anomalyco/opencode` `v1.14.24` |
| Official release source commit | `da6683fedcbb57a36c4ba54ba5ad00dd8bc2da65` |
| Original staged-context fork commit | `e715efaa1b15fa76d57480648ae42700785da842` |
| Ported upstream source commit | `c130b40e08d244b68303c85526c546d5f66916f4` on branch `avalonia/staged-context-v1.14.24` |
| Parent gitlink state | parent task worktree points `upstream/opencode` at port commit `c130b40e08d244b68303c85526c546d5f66916f4`, now reachable from `origin/avalonia/staged-context-v1.14.24` in the configured submodule remote |
| Runtime artifact path | `upstream/opencode/packages/opencode/dist/opencode-windows-x64-baseline/bin/opencode.exe` |
| Runtime artifact SHA-256 | `F02D5CD7FF7A94D7C90B1BF91DDB2E35428D9B192BC61975818394734F72E5E8` |
| Resolver proof path | `OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT=<artifact bin directory>`, `OPENCODE_AVALONIA_ENABLE_DEV_SOURCE_LAUNCH=0`, poisoned `PATH` |
| Runtime cache key | not used for the override proof; the resolver launches the explicit override artifact |
| Capability behavior | `SupportsStagedContext` remains false until a real stage or clear route call succeeds; route-missing sidecars throw `NotSupportedException` and keep the feature fail-closed |
| Live route validation | `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~SupportedSidecarArtifactExposesStagedContextRoute"` with `OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT` set to the artifact directory |
| Live provider validation | `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~SupportedSidecarArtifactInjectsStagedContextIntoNextProviderRequestOnly"` with `OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT` set to the artifact directory |
| Supported claim | local override artifact is proven; default official `anomalyco/opencode` `v1.14.24` sidecar is still unsupported for this route |

## Implementation Plan

### Phase 1: Make A Supported Route-Containing Sidecar Real
Goal: turn the source seam into the actual runtime artifact the sample host/control launches.

- Initialize `upstream/opencode` inside the task worktree.
- Verify `e715efaa1` contains:
  - `POST /session/:sessionID/context/stage`
  - `GET /session/:sessionID/context/stage`
  - `DELETE /session/:sessionID/context/stage/:contextID?`
  - prompt-loop injection before provider message conversion and before the visible prompt.
- Rebase or port the staged-context fork change onto the intended upstream release line, preferably the current resolver release or a newer chosen release.
- Build a runnable sidecar artifact from that ported commit for the current RID first.
- Choose the supported artifact intake path:
  - resolver release repository/tag if publishing a real release, or
  - app-local/override artifact path for a repo-local supported proof slice.
- Record the full source-vs-artifact matrix: upstream source commit, base tag, parent gitlink, artifact path/repository/tag, cache key/install path, capability behavior, and live validation command.

### Phase 2: Prove The Sidecar Route Works Through The Supported Launch Path
Goal: prove the exact binary OpenCodeAvalonia launches exposes staged context.

- Add a `Risk=RuntimeSidecar` live test that disables dev-source launch and poisons ambient `PATH`.
- Force the resolver to use the route-containing artifact through the selected supported path.
- Start a real `OpenCodeRuntimeSession` through the normal runtime path.
- Call `StageContextAsync` with a sentinel ASCII payload.
- Assert the call succeeds, `SupportsStagedContext` becomes true, and `StagedContextStatus` reports pending bytes/tokens.
- Add clear-route coverage for `ClearStagedContextAsync` if the implementation exposes or needs clearing.

### Phase 3: Prove The Bytes Reach The Provider Request Once
Goal: prove the button does more than hit a route.

- Configure the sidecar to use a local inspectable OpenAI-compatible provider endpoint or equivalent request-capture provider.
- Stage a unique sentinel payload.
- Submit a separate visible manual prompt.
- Assert the captured provider request contains the staged sentinel and the visible prompt.
- Assert the transcript visible user prompt remains only the user's visible prompt text.
- Submit a second prompt and assert the sentinel is not sent again.

This is the decisive proof that the original requirement works.

### Phase 4: Runtime/Control Hardening
Goal: remove small remaining knots around the now-real feature.

- Clear tracked staged-context status when active session state is cleared or `/new` starts a new conversation.
- Add fake-server `DELETE /context/stage` support plus tests for explicit clear behavior.
- Decide whether to proactively probe `GET /context/stage` after active-session creation, or keep lazy support discovery on first stage call.
- If proactive probing is added, keep it side-effect-free and do not infer route support from source/gitlink only.
- Keep the button behavior fail-closed for unsupported sidecars.

### Phase 5: Sample Button Acceptance
Goal: make the user-facing button unambiguous.

- Keep the sample button as `Stage hidden context` or equivalent; do not call it compact or summarize.
- On click, generate the requested ASCII byte payload and call `OpenCodeControl.StageContextAsync(...)`.
- Do not call `SetDraftText`, `AppendDraftText`, `SubmitPromptAsync`, `prompt_async`, fake diagnostics, or fake compaction APIs.
- Keep composer focused after success so the operator can type the real next prompt.
- Show success text and footer staged estimate.
- Add or strengthen a sample-host test that proves the footer visibly reflects staged context after the button succeeds.

## Acceptance Criteria
- Clicking the button stages the requested byte count into the current conversation for the next manual prompt.
- The composer draft remains unchanged and focused.
- No prompt is submitted by the button.
- No transcript message, `Working`, `Compacted`, summary, continuation, or diagnostics row is fabricated by the button.
- The footer shows an approximate pending staged contribution after successful staging.
- The next visible prompt uses the hidden staged context once.
- Unsupported sidecars produce a clear unsupported-runtime failure and do not silently fall back.
- A live sidecar test proves route availability through the supported resolver path.
- A provider request capture proves the bytes actually reach the model request and are consumed once.

## Validation Results
- `bun test test/session/staged-context.test.ts`: passed, `1 pass`, `8 expect()` calls.
- `dotnet build OpenCodeAvalonia.sln`: passed, `0` warnings, `0` errors.
- `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"`: passed after latest `origin/dev` integration, `218` tests across Core, Runtime, Controls, and SampleHost fast suites.
- `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~OpenCodeRuntimeSessionTests"`: passed earlier in the implementation pass, `73` tests.
- `dotnet test tests/OpenCodeAvalonia.SampleHost.Tests/OpenCodeAvalonia.SampleHost.Tests.csproj --filter "FullyQualifiedName~SampleHostStagesHiddenContextWithoutSubmittingPromptOrEditingComposer|FullyQualifiedName~SampleHostReportsUnsupportedHiddenContextWithoutSubmittingPrompt"`: passed earlier in the implementation pass, `2` tests.
- `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~SupportedSidecarArtifactExposesStagedContextRoute|FullyQualifiedName~SupportedSidecarArtifactInjectsStagedContextIntoNextProviderRequestOnly"` with `OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT` set to the local artifact directory and dev-source launch disabled: passed after latest `origin/dev` integration, `2` tests.
- `git push origin HEAD:refs/heads/avalonia/staged-context-v1.14.24` in `upstream/opencode`: passed with hooks enabled after temporarily materializing Windows symlink placeholders as their target declaration content for local typecheck only; no symlink workaround files were committed.

Known upstream Windows caveats from the build/proof pass:
- `bun install --frozen-lockfile` hit Windows symlink/native rebuild issues; `bun install --frozen-lockfile --ignore-scripts` succeeded for this source-test/build path.
- Broader upstream prompt/snapshot tests had pre-existing Windows/test-environment timeouts and `Session not found` failures outside this staged-context seam; the focused staged-context source test passed.

## Do Not Do
- Do not go back to composer draft injection.
- Do not stage through `/prompt_async` or a no-reply prompt.
- Do not fake compaction or diagnostics to make the UI appear to work.
- Do not rely on ambient `opencode` from `PATH`.
- Do not claim success from source tests, Bun tests, or fake-server .NET tests alone.

## Final Judgment
The original button behavior is now proven for the local route-containing override sidecar: the sample/control path stages hidden provider-only context without mutating the composer or submitting a prompt, the live sidecar route accepts and clears staged context through the supported resolver path, and the captured provider request contains the staged sentinel only on the next manual prompt. The default official `anomalyco/opencode` `v1.14.24` sidecar remains unsupported for this route, so broader default support still requires publishing or otherwise intaking a fetchable route-containing sidecar artifact and a reachable upstream gitlink.

## Sidecar Completion Update
The follow-up sidecar completion work in `plans/2026-04-27-staged-context-sidecar-completion-plan.md` intakes a route-containing Windows x64 sidecar into the default OpenCodeAvalonia runtime path as an app-local archive at `src/OpenCodeAvalonia.Runtime/runtimes/win-x64/native/opencode-windows-x64-baseline.zip`.

Final artifact facts from that follow-up:

| Item | Value |
| --- | --- |
| Upstream source commit | `c130b40e08d244b68303c85526c546d5f66916f4` |
| Base release line | official OpenCode `v1.14.24` |
| App-local archive | `src/OpenCodeAvalonia.Runtime/runtimes/win-x64/native/opencode-windows-x64-baseline.zip` |
| Source executable SHA-256 | `9AB0AB13478493266DDC6258D76F6A014413680165D10BAAF9B03DD98E74D5DB` |
| App-local archive SHA-256 | `DABD8B75813C3416A46708661B785637BECBE7B3E53FC2EB104EF393B7350ECD` |
| Runtime cache key | `app-local/1.14.24/win-x64/dabd8b75813c3416/opencode.exe` under the configured runtime cache root |
| Default-path proof | staged-context route and provider-once live tests pass with `OPENCODE_AVALONIA_RUNTIME_ASSET_ROOT` unset, dev-source launch disabled, and ambient `PATH` poisoned |

The official external `anomalyco/opencode` `v1.14.24` release asset still does not contain the route; default support for this repo's Windows x64 path comes from the checked-in app-local archive built from the ported source commit.
