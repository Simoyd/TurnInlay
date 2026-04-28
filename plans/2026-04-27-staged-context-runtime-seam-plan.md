# Staged Context Runtime Seam Plan

## Supersession Note
This plan is historical for the sample/debug context-button direction. The current sample/debug path is visible conversation/history context through `AppendVisibleContextAsync`, not provider-only staged context. Provider-only staged context remains an advanced custom-artifact seam only; current runtime proof must use the custom-sidecar path and must not rely on official `anomalyco/opencode` sidecars, old caches, or ambient `PATH` executables. See `plans/2026-04-27-visible-context-history-remediation-plan.md`, `docs/decisions/2026-04-27-custom-sidecar-only-runtime-policy.md`, and `docs/decisions/2026-04-28-first-rc-current-rid-sidecar-scope.md`.

## Status
- Status: source/runtime adapter implemented; supported packaged sidecar availability is artifact-gated
- Owner: current agent thread
- Branch: `ai/staged-context-seam`
- Worktree: `C:\Users\operator\source\repos\worktrees\OpenCodeAvalonia-staged-context-seam`
- Upstream submodule commit: `e715efaa1` (`add staged context route`)
- 2026-04-27 artifact-gate correction: the validation below proves source and fake-server/runtime adapter shape only. Current built-in runtime authority is the selected custom sidecar path, so staged context is optional and fail-closed unless that selected runtime artifact exposes `/session/:sessionID/context/stage`.

## Source-Vs-Artifact Matrix
- Upstream source commit: `e715efaa1` on the fork line, adding the staged-context route.
- Parent gitlink: points at `e715efaa1` when the submodule is initialized, but a gitlink alone is not runtime proof.
- Supported resolver artifact: historical value was `anomalyco/opencode` `v1.14.24`; current built-in resolver policy is custom-sidecar-only unless this plan is being read as historical evidence.
- Artifact status: default packaged sidecar support for staged context is not proven by this plan.
- Runtime behavior after cleanup: `StageContextAsync` succeeds only when the active sidecar route exists; a missing route marks the capability unsupported and throws `NotSupportedException` without draft injection, prompt submission, fake diagnostics, or fake compaction facts.
- Required future validation before claiming default packaged-sidecar support: a `Risk=RuntimeSidecar` live-sidecar test against the same artifact path the resolver launches.

## Goal
Create a real staged-context seam for the sample host and reusable runtime path:

- Host provides a large generated context payload.
- The payload is staged against the active OpenCode session.
- The payload is not written into the visible composer draft.
- The payload does not submit a prompt.
- The next real user prompt includes the staged payload in the provider request context.
- The staged payload is consumed once.
- Transcript compaction UI appears only if the real runtime emits real compaction metadata after the turn.

## Upstream Scope
- Add an in-memory `SessionStagedContext` service under `upstream/opencode/packages/opencode/src/session/`.
- Add `POST /session/:sessionID/context/stage`, `GET /session/:sessionID/context/stage`, and `DELETE /session/:sessionID/context/stage/:contextID?` routes.
- Inject staged provider-only context in `SessionPrompt.runLoop` before provider message conversion and before the real visible user prompt in model-message order.
- Do not persist staged context as transcript messages or parts.
- Do not stage through `prompt_async`, `noReply`, fake diagnostics, or fake tool results.

## OpenCodeAvalonia Scope
- Add `OpenCodeStagedContext` and optional `IOpenCodeStagedContextSession` to core contracts.
- Implement `IOpenCodeStagedContextSession` in `OpenCodeRuntimeSession` using the upstream route.
- Add `OpenCodeControl.StageContextAsync(...)` as a host-hookup method.
- Historical implementation target: replace sample-host composer draft staging with hidden staged-context route calls. Current sample/debug context path uses visible conversation/history instead.

## Acceptance Criteria
- Clicking the sample context button calls staged-context, not composer draft APIs.
- Clicking the sample context button does not call prompt submission.
- Staging can create/attach a real session if needed, but creates no transcript messages.
- A later manual prompt sends only the visible user prompt through `prompt_async`; the hidden context is already staged server-side.
- OpenCodeAvalonia tests prove route/body shape and no prompt submission.
- Existing compaction projection tests continue to pass.

## Validation Plan
- Targeted runtime tests for `StageContextAsync` route behavior.
- Targeted sample-host test for button behavior.
- Targeted control test for `OpenCodeControl.StageContextAsync` delegation.
- Upstream typecheck when feasible.
- `dotnet build OpenCodeAvalonia.sln`.
- `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"`.

## Validation Results
- `bun run typecheck` in `upstream/opencode/packages/opencode` passed after dependency hydration; the first `bun install --frozen-lockfile` attempt failed during `tree-sitter-powershell` native rebuild on Windows, but installed enough workspace dependencies for typecheck to run.
- `bun test test\session\staged-context.test.ts` in `upstream/opencode/packages/opencode` passed.
- `dotnet test tests\OpenCodeAvalonia.Runtime.Tests\OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~StageContextCreatesSessionAndDoesNotSubmitPrompt"` passed.
- `dotnet test tests\OpenCodeAvalonia.Controls.Tests\OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~StageContextAsyncDelegatesWithoutSubmittingPromptOrChangingDraft"` passed.
- `dotnet test tests\OpenCodeAvalonia.SampleHost.Tests\OpenCodeAvalonia.SampleHost.Tests.csproj --filter "FullyQualifiedName~SampleHostStagesHiddenContextWithoutSubmittingPromptOrEditingComposer"` passed.
- `dotnet build OpenCodeAvalonia.sln` passed.
- Initial `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` hit a transient headless UI failure in `FirstShareShowsConfirmationAndCopiesReturnedUrl`; the exact failed test passed on rerun.
- Final `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` passed.
