# 2026-04-24 Streaming Flicker Fix Plan

## Status
Completed

## Problem
Assistant streaming can visually flicker by showing individual generated chunks or short partial replacements for several seconds, then replacing them with the final assembled output when the runtime reconciles with the authoritative message endpoint.

The expected behavior is one stable assistant bubble whose text grows monotonically as supported text deltas arrive, with full refresh used only as reconciliation rather than as visible fragment replacement.

## Assumptions And Unknowns
Assumptions:
- The symptom belongs to the product runtime/control streaming path, not the sample host shell.
- Upstream can send repeated text part updates during a live run in addition to `message.part.delta` events.
- For one known text/reasoning part id, a shorter replacement during streaming is more likely a partial fragment than a real intentional truncation.
- Full refresh remains the authority at stable boundaries, so the fix should preserve final reconciliation.

Unknowns:
- Exact provider/event ordering can vary, so the fix should be conservative and covered by fake SSE regression tests rather than hard-coding one provider's cadence.
- Manual GUI smoke against a real provider may still be needed to tune perceived streaming cadence after automated tests pass.

## Investigation Plan
- Trace runtime SSE handling for `message.updated`, `message.part.updated`, `message.part.delta`, and full refresh reconciliation.
- Trace control transcript sync to confirm stable message view items are reused and the flicker is not caused by collection resets.
- Add a focused runtime regression that reproduces fragment replacement before final endpoint reconciliation.

## Implementation Plan
- Preserve accumulated live text/reasoning when an in-flight `message.part.updated` event carries a shorter replacement for an existing text/reasoning part.
- Keep normal replacement behavior for non-text parts, longer authoritative text updates, and full refresh reconciliation.
- Avoid public API changes and keep the behavior inside the runtime adapter.
- Update durable docs to record the tightened streaming rule.

## Acceptance Criteria
- Repeated live part updates cannot make a streamed assistant bubble regress from accumulated text to a shorter chunk for the same part id.
- Full refresh can still reconcile the final authoritative message.
- Existing transcript virtualization and bottom-lock behavior remain unchanged.
- Public control contracts remain unchanged.

## Validation Target
- `dotnet test tests\OpenCodeAvalonia.Runtime.Tests\OpenCodeAvalonia.Runtime.Tests.csproj --filter MessagePartUpdatesDoNotReplaceAccumulatedStreamingTextWithFragments`
- `dotnet build OpenCodeAvalonia.sln`
- `dotnet test OpenCodeAvalonia.sln`

## Work Board
- [x] status: done | owner: current task worktree | file scope: `src/OpenCodeAvalonia.Runtime`, runtime tests | deliverable: stable accumulated assistant streaming | verification: targeted runtime regression | blocker: none | done-when: live shorter part updates do not visibly replace accumulated text
- [x] status: done | owner: current task worktree | file scope: `docs/reference/control-contract.md`, `docs/architecture/current-state.md`, this plan | deliverable: durable docs aligned with behavior | verification: docs reviewed against implementation | blocker: none | done-when: streaming rule records monotonic live text accumulation with final reconciliation

## Implementation Notes
- `OpenCodeRuntimeSession` now merges live text/reasoning part updates with existing accumulated text for the same part id.
- If an in-flight `message.part.updated` event supplies shorter text than the text already accumulated through deltas, the runtime preserves the accumulated text and keeps any newer part metadata.
- Longer/equal live text updates, non-text parts, and full transcript refresh reconciliation keep their existing replacement behavior.

## Validation Results
- `dotnet test tests\OpenCodeAvalonia.Runtime.Tests\OpenCodeAvalonia.Runtime.Tests.csproj --filter MessagePartUpdatesDoNotReplaceAccumulatedStreamingTextWithFragments` passed.
- `dotnet test tests\OpenCodeAvalonia.Runtime.Tests\OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~MessagePart"` passed.
- `dotnet build OpenCodeAvalonia.sln` passed. The first run overlapped with solution tests and reported transient Windows file-copy retry warnings from test output locks, then succeeded.
- `dotnet test OpenCodeAvalonia.sln` passed on rerun after the build/test file-lock overlap cleared: Core `5`, Runtime `31`, Controls `56`, SampleHost `5`.

## Residual Risks / Follow-ups
- Manual GUI smoke against a real provider is still useful to confirm perceived cadence, but the runtime regression now covers the fragment-regression shape reported in the UI.
