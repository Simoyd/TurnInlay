# Staged Context Footer Counter Plan

## Status
- Owner: current agent in `C:\Users\operator\source\repos\worktrees\OpenCodeAvalonia-staged-context-counter`
- Branch: `ai/staged-context-counter`
- Started: 2026-04-27

## Problem
The sample-host hidden-context button can stage provider-only text, but the control footer still shows the previous transcript-derived context total such as `Context 9.1K`. The footer currently reads only completed transcript diagnostics (`tokens.total` or `total`) and has no pending staged-context state, so successful staging looks like a no-op before the next prompt.

## Findings
- `OpenCodeControlViewModel` computes `ContextSizeText` from `_contextTokenCount`, which is extracted only from transcript diagnostics.
- `OpenCodeRuntimeSession.StageContextAsync` posts `/session/{id}/context/stage` but does not track staged bytes/tokens or raise a change notification.
- Upstream has no pre-submit token endpoint for staged context; the only safe pre-submit value is a local estimate matching upstream's `length / 4` token estimator.
- The sample button intentionally must not edit the visible composer or submit a prompt.

## Implementation
- Add a normalized staged-context status surface in core contracts.
- Have the runtime track pending staged context count, UTF-8 byte count, and estimated tokens after successful stage calls.
- Clear the pending staged estimate after prompt submission accepts and when staged context is explicitly cleared.
- Update the footer counter to include pending staged estimated tokens and label them as staged instead of fabricating transcript diagnostics.
- Add focused runtime/control/sample tests and update durable docs.

## Validation
- Targeted staged-context tests passed:
  - `StageContextCreatesSessionAndDoesNotSubmitPrompt`
  - `StageContextAsyncDelegatesWithoutSubmittingPromptOrChangingDraft`
  - `ContextFooterIncludesPendingStagedContextEstimate`
  - `SampleHostStagesHiddenContextWithoutSubmittingPromptOrEditingComposer`
- `dotnet build OpenCodeAvalonia.sln` passed.
- `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` passed.
