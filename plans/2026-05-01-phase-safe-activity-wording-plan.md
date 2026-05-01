# Phase-Safe Activity Wording Plan

## Scope
- Remove user-visible legacy final-response waiting text from current runtime/control status display paths.
- Normalize active tool wording from `Running tools` to `Using tools`.
- Derive assistant activity wording from currently observable runtime facts without adding a public host-facing phase API.
- Keep durable docs aligned with the current wording contract.

## Assumptions And Unknowns
- Observable runtime facts are limited to session state, pending approval/question, current tool activity, upstream busy state, and normalized transcript messages/parts/metadata.
- Approval/question wording keeps precedence over activity derivation.
- No upstream OpenCode/source or sidecar route change is needed.
- No new `IOpenCodeSession` phase enum/API is expected; if implementation proves otherwise, this task blocks.
- Historical plan text may still mention the legacy string as history, but current docs/display paths must not present it as current behavior.

## Done Ledger
| Item | Status | Evidence | Blocker |
| --- | --- | --- | --- |
| Create exclusive worktree from `origin/dev` | Complete | `scripts/agent-start-task-worktree.ps1 -TaskSlug phase-safe-activity-wording` created `ai/phase-safe-activity-wording` at `C:\Users\operator\source\repos\worktrees\OpenCodeAvalonia-phase-safe-activity-wording` | None |
| Replace runtime legacy unfinished-turn wording with phase-safe labels | Complete | `OpenCodeRuntimeSession.ApplyStatus` now derives `Starting response`, `Compacting context`, `Responding`, `Thinking`, `Using tools`, or `Working` from observable current-turn facts | None |
| Normalize runtime active tool wording to `Using tools` | Complete | Pending/running `ToolActivities` status branch now emits `Using tools` | None |
| Use observable facts for generic upstream busy/running where available | Complete | `_upstreamBusy` fallback now calls the same latest-turn activity derivation before falling back to `Working` | None |
| Defensively normalize host-provided legacy status in control VM | Complete | `OpenCodeControlViewModel` normalizes legacy final-response waiting text and `Running tools` before toolbar/inline activity display | None |
| Update focused runtime/control tests | Complete | Added runtime phase derivation tests and control legacy-normalization regression; updated non-terminal tool turn and tool-indicator expectations | None |
| Update current docs | Complete | `docs/reference/control-contract.md` and `docs/architecture/current-state.md` now document phase-safe activity wording | None |
| Grep legacy string and verify only allowed residual references remain | Complete | `*.cs` matches are limited to the control normalization branch and regression tests; `*.md` matches are limited to historical `plans/2026-04-30-compaction-streaming-summary-ui-plan.md` | None |
| Validate focused tests and build/fast suite as feasible | Complete | Focused runtime/control tests passed; `dotnet build OpenCodeAvalonia.sln -m:1` passed; `dotnet test OpenCodeAvalonia.sln --no-build --filter "Speed!=Slow"` passed | None |
| Commit local task branch without push | Pending final workflow step | Ready for `scripts/agent-commit-task.ps1`; no push requested | None |

## Validation Evidence
- `dotnet test OpenCodeAvalonia.sln --filter "RuntimeKeepsNonTerminalToolTurnBusyAndRejectsOverlappingPrompt|RuntimeShowsStartingResponseBeforeAssistantActivity|RuntimeUsesObservableAssistantTextForBusyStatus|RuntimeUsesObservableReasoningForBusyStatus|RuntimeShowsCompactingContextForCurrentTurnCompactionActivity|ThinkingIndicatorShowsInsideActiveAssistantMessageBelowBubbleCopyAction|LegacyWaitingForFinalResponseStatusIsNormalizedBeforeDisplay|TranscriptProjectsInProgressCompactionWithLiveSummaryMessage"` initially hit a transient parallel build file lock on `OpenCodeAvalonia.Runtime.dll`; the targeted runtime/control assemblies that built in that run passed.
- `dotnet build OpenCodeAvalonia.sln -m:1` passed.
- `dotnet test tests/OpenCodeAvalonia.Runtime.Tests/OpenCodeAvalonia.Runtime.Tests.csproj --no-build --filter "RuntimeKeepsNonTerminalToolTurnBusyAndRejectsOverlappingPrompt|RuntimeShowsStartingResponseBeforeAssistantActivity|RuntimeUsesObservableAssistantTextForBusyStatus|RuntimeUsesObservableReasoningForBusyStatus|RuntimeShowsCompactingContextForCurrentTurnCompactionActivity"` passed: 5 tests.
- `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --no-build --filter "ThinkingIndicatorShowsInsideActiveAssistantMessageBelowBubbleCopyAction|LegacyWaitingForFinalResponseStatusIsNormalizedBeforeDisplay|TranscriptProjectsInProgressCompactionWithLiveSummaryMessage"` passed: 3 tests.
- `dotnet test OpenCodeAvalonia.sln --no-build --filter "Speed!=Slow"` passed: 276 tests.

## Manual Blocker And Bypass Ledger
| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| None | None | None | None | None | Not needed | Clear | Continue |
