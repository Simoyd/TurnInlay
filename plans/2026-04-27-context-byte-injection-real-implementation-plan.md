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
- The parent repo gitlink points at fork source commit `e715efaa1`, which contains staged-context routes and prompt-loop injection, but the submodule is uninitialized in this task worktree.
- A source gitlink is not a runnable sidecar. The supported runtime path launches the packaged sidecar, not the local TypeScript source, unless explicit dev-source launch is enabled and selected.
- The current supported behavior on a route-missing sidecar is correctly `NotSupportedException` and `SupportsStagedContext = false`.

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

## Do Not Do
- Do not go back to composer draft injection.
- Do not stage through `/prompt_async` or a no-reply prompt.
- Do not fake compaction or diagnostics to make the UI appear to work.
- Do not rely on ambient `opencode` from `PATH`.
- Do not claim success from source tests, Bun tests, or fake-server .NET tests alone.

## Final Judgment
We can implement the original button correctly now because the correct normalized seam exists and the prior fake/draft approaches have been eliminated. We cannot honestly claim the button works on the default packaged runtime until a route-containing sidecar artifact is intaken and live-validated. The next implementation should therefore be an upstream-runtime artifact intake plus live proof task, not another UI workaround.
