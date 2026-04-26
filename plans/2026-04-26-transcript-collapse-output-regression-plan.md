# Transcript Collapse Output Regression Plan

Date: 2026-04-26

## Status
- Status: implemented locally, validation passed
- Owner: current OpenCodeAvalonia task thread
- Branch: `ai/fix-transcript-collapse-output`
- Worktree: `C:\Users\operator\source\repos\worktrees\OpenCodeAvalonia-fix-transcript-collapse-output`
- Deliverable: restore later assistant output visibility and suppress empty `Working` rows when no transcript content is actually collapsed
- Verification: targeted runtime/control regressions, `dotnet build OpenCodeAvalonia.sln`, and gated fast test suite

## User Report
- After the tight transcript density/work-span collapse change, the sample host can show only the first assistant output while later prompts remain visible without their assistant outputs.
- The transcript can also show a `Working` line for a simple assistant response where no tools, reasoning, or intermediate content were actually collapsed.
- Desired behavior: never hide output after later prompts, and do not show `Working` unless it represents hidden operational transcript content.

## Diagnosis
- Control projection currently inserts the synthetic `Working` row for every complete runtime work boundary, even when the boundary has no visible intermediate messages to hide.
- Runtime work-boundary construction groups assistant messages by `parentID` alone. If upstream parent linkage is broader or surprising across a multi-prompt session, an earlier boundary can classify later assistant messages as intermediate work and the control projection can hide them.
- The safe invariant is that a live prompt boundary can only collapse messages in that prompt's transcript segment: after its submitted user message and before the next submitted user prompt.
- If deterministic facts are incomplete or ambiguous, preserve raw transcript visibility rather than collapsing.

## Assumptions
- The transcript list is chronological for live runtime messages.
- Built-in prompt submission remains effectively one active run at a time for this control path.
- A plain prompt/final answer turn with no hidden intermediate transcript content should render as normal user and assistant groups, not `user`, `Working`, `assistant`.

## Implementation Checklist
- [x] Add a runtime regression test proving a later prompt's assistant output is not included in an earlier prompt boundary when parent metadata is broad or stale.
- [x] Add a control regression test proving a complete boundary with no visible intermediate messages does not create a `Working` row.
- [x] Add a defensive control regression test proving a later boundary's final output remains visible even if earlier boundary metadata is broad.
- [x] Constrain runtime work-boundary candidates to the segment before the next submitted prompt.
- [x] Require the control to have at least one actual source message to hide before inserting a synthetic `Working` row.
- [x] Update current-state/control-contract documentation to capture the safer collapse invariant.
- [x] Run targeted tests, build, and gated fast tests.

## Validation Notes
- Targeted runtime tests should exercise the boundary builder through the public runtime session surface rather than a private helper.
- Targeted control tests should inspect view-model projection and visible text so the regression matches the sample-host symptom.
- Targeted runtime boundary tests passed: `RuntimeWorkBoundaryDoesNotCaptureAssistantOutputAfterNextSubmittedPrompt` and `RuntimeExposesCompletedPromptWorkBoundaryAfterFinalAssistantFinishAndIdle`.
- Targeted control projection tests passed: `TranscriptDoesNotShowWorkingRowWhenBoundaryHidesNoMessages`, `TranscriptKeepsLaterFinalOutputVisibleWhenBoundaryIntermediateIdsAreBroad`, and `TranscriptCollapsesCompletedRuntimeWorkBoundaryToWorkingRow`.
- `dotnet build OpenCodeAvalonia.sln` passed.
- `dotnet test OpenCodeAvalonia.sln --no-build --filter "Speed!=Slow"` passed: Core `9`, Runtime `60`, Controls `102`, SampleHost `7`.
- Relevant risk groups passed: `Risk=TranscriptRendering` Controls `1`, `Risk=ControlRichSurface` Controls `1`, and `Risk=TranscriptScroll` Controls `13`.
- A first parallel targeted controls run hit a build-time file lock while the runtime target was also building; the same controls target passed when rerun alone.
