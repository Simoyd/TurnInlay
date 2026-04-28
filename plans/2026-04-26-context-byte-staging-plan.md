# Context Byte Staging Plan

## Supersession Note
This plan is historical and must not be used to implement the sample/debug context helper. The later visible-context path supersedes composer draft byte staging: generated context is appended as visible session history through `AppendVisibleContextAsync`, the composer is not mutated, and no prompt, diagnostics, `Working`, or `Compacted` facts are fabricated. See `plans/2026-04-27-visible-context-history-remediation-plan.md` and `docs/reference/control-contract.md`.

## Status
- Status: implemented and validated
- Owner: current agent thread
- Branch: `ai/context-byte-staging`
- Worktree: `C:\Users\operator\source\repos\worktrees\OpenCodeAvalonia-context-byte-staging`

## Corrected Feature Intent
- The sample-host top button must not compact anything.
- The sample-host top button must not submit a prompt.
- The sample-host top button must not replace the real runtime/control path with a fake session.
- The sample-host top button should generate a large ASCII context payload into the control composer draft and focus the composer.
- The operator manually clicks/types inside the control and sends the prompt afterward.
- Runtime-owned automatic compaction should appear only if OpenCode decides to compact after the later real prompt; sample code must not fabricate compaction transcript facts.

## Wrong Direction To Undo
- Remove the sample-host `SampleCompactionDebugSession` path from the normal host surface.
- Remove user-visible transcript-collapse/compaction fixture copy from the sample host.
- Remove sample-host tests that assert fake session binding, disabled input, fake `tokens.total`, or host-provided compaction-collapse facts.
- Supersede previous fake-compaction fixture plans with this plan for the sample-host feature direction.

## Useful Work To Preserve
- Keep reusable control compaction projection for real normalized runtime facts.
- Keep fail-closed validation for incomplete or inconsistent compaction-collapse facts.
- Keep control tests that prove complete runtime-shaped facts render and bad facts remain raw.

## Implementation Checklist
- [x] Rename the sample-host input/button to context byte staging.
- [x] Generate bounded ASCII payload text into the `OpenCodeControl` draft with `SetDraftText`.
- [x] Focus the composer without invoking `SubmitPromptAsync`.
- [x] Keep `RuntimeConfiguration`, `Session`, `AllowUserInput`, and active runtime state untouched.
- [x] Delete the fake sample compaction session file.
- [x] Replace sample-host tests with assertions that staging changes only the draft and does not submit or fabricate transcript facts.
- [x] Update durable docs to describe context-byte staging instead of a transcript-collapse fixture.
- [x] Run targeted sample-host tests, targeted control compaction tests, build, and fast tests.

## Validation
- `dotnet test tests\OpenCodeAvalonia.SampleHost.Tests\OpenCodeAvalonia.SampleHost.Tests.csproj --filter "FullyQualifiedName~SampleHostStagesContextBytesInComposerWithoutSubmittingPrompt"` passed.
- `dotnet test tests\OpenCodeAvalonia.Controls.Tests\OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~TranscriptProjectsCompactionBoundaryAsExpandableWorkingAndSummaryRows|FullyQualifiedName~TranscriptPreservesRawCompactionContentWhenCollapseFactsAreMissing|FullyQualifiedName~TranscriptPreservesRawCompactionContentWhenCompactionCollapseFactsAreInconsistent"` passed.
- `dotnet build OpenCodeAvalonia.sln` passed.
- `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` passed.

## Acceptance Criteria
- Clicking the context button fills the control composer with generated context bytes and a prompt hint.
- Clicking the context button sends no prompt and creates no session by itself.
- Clicking the context button does not create `Working`, `Compacted`, summary, continuation, or diagnostic transcript messages.
- The operator can manually edit/send the staged draft from inside the control.
- Any later compaction UI comes only from runtime-owned metadata emitted after a real prompt.
