# Fake Context Runtime Seam Plan

Date: 2026-04-26

## Supersession Note
This is a historical sample fixture record. It remains useful as evidence for why fabricated context/compaction facts were rejected, but it is not a current runtime proof path. Current context injection uses visible conversation/history append, and current collapse uses authoritative custom-sidecar `/turns` facts or fail-closed raw transcript rendering.

## Status
- Status: implemented locally on `ai/fake-context-runtime-seam`.
- Owner: current OpenCodeAvalonia task thread.
- Worktree: `C:\Users\operator\source\repos\worktrees\OpenCodeAvalonia-fake-context-runtime-seam`.
- Deliverable: correct the sample-host fake compaction path so it does not imply real runtime compaction or provider-backed continuation, and harden the control against inconsistent host-provided compaction facts.

## Root-Cause Synthesis
- Three xhigh root-cause reviews found the prior approach conflated a UI projection fixture with real runtime compaction proof.
- The fake fixture manufactured `OpenCodeTranscriptCompactionCollapse` facts and then accepted local prompts, so the control correctly rendered authoritative-looking compaction UI and local acknowledgement text even though no OpenCode runtime or provider participated.
- Fake `tokens.total` diagnostics can exercise context-size display but cannot trigger or prove upstream automatic context-pressure compaction.
- A truthful automatic compaction proof without huge provider prompts needs an authoritative runtime/upstream seam for compaction decisions and continuation facts.

## Implementation Plan
- Keep the sample fixture sample-only and UI-only: disable normal prompt input in fixture mode and make all visible/debug text say it is a transcript-collapse rendering fixture, not runtime continuation.
- Make the fake compaction facts internally consistent with the normalized runtime shape, and label the preview as fixture-only so any rendered `Compacted` row is visibly non-authoritative.
- Add control-side fail-closed validation before projecting compaction collapse rows. If supplied facts are missing, contradictory, impossible, or not backed by transcript messages, preserve raw transcript content.
- Update tests and docs so this remains a control rendering fixture while real automatic context-pressure proof is explicitly deferred to a runtime/upstream seam.

## Non-Goals
- Do not fake provider/model continuation after a fixture load.
- Do not infer compaction from token diagnostics, static transcript order, or sample-host text.
- Do not add a production host/runtime injection API in this slice.
- Do not edit upstream OpenCode in this slice.

## Future Seam Direction
- Add a future generic runtime/upstream seam for authoritative compaction lifecycle facts: automatic/manual reason, threshold/context-window facts, summary id, continuation/replay ids, compacted range id, and final-output linkage.
- Until that seam exists, OpenCodeAvalonia can prove normalized adapter/control projection with deterministic facts but cannot honestly prove real automatic context-pressure compaction without a large live prompt/provider path.

## Validation Target
- `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~TranscriptPreservesRawCompactionContentWhenCompactionCollapseFactsAreInconsistent|FullyQualifiedName~TranscriptProjectsCompactionBoundaryAsExpandableWorkingAndSummaryRows"`
- `dotnet test tests/OpenCodeAvalonia.SampleHost.Tests/OpenCodeAvalonia.SampleHost.Tests.csproj --filter "FullyQualifiedName~SampleHostLoadsLocalCompactionUiFixtureWithoutRuntimeStartup"`
- `dotnet build OpenCodeAvalonia.sln`
- `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"`

## Validation Result
- `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~TranscriptPreservesRawCompactionContentWhenCompactionCollapseFactsAreInconsistent|FullyQualifiedName~TranscriptProjectsCompactionBoundaryAsExpandableWorkingAndSummaryRows"` passed.
- `dotnet test tests/OpenCodeAvalonia.SampleHost.Tests/OpenCodeAvalonia.SampleHost.Tests.csproj --filter "FullyQualifiedName~SampleHostLoadsLocalCompactionUiFixtureWithoutRuntimeStartup"` passed.
- `dotnet build OpenCodeAvalonia.sln` passed.
- First `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` attempt hit two unrelated control composer timing/threading failures; both exact failed tests passed on rerun.
- Final `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` passed cleanly.
- During merge-to-`origin/dev` closeout, latest `origin/dev` merged cleanly into `ai/fake-context-runtime-seam` at `3c58cec` with no conflicts.
- Post-merge focused control and sample-host fixture tests passed.
- Post-merge `dotnet build OpenCodeAvalonia.sln` passed.
- Post-merge `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` passed cleanly.
