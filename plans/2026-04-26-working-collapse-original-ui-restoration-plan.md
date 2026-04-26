# Working Collapse Original UI Restoration Plan

Date: 2026-04-26

## Status
- Status: implemented locally on `ai/restore-working-expansion-ui`.
- Owner: current OpenCodeAvalonia task thread.
- Branch: `ai/restore-working-expansion-ui`.
- Worktree: `C:\Users\operator\source\repos\worktrees\OpenCodeAvalonia-restore-working-expansion-ui`.
- Deliverable: remove the nested working-detail bubble and make expanded high-level collapse rows reveal the original message UI instead of a separate summary/detail template.
- Validation target: focused control transcript tests, `dotnet build OpenCodeAvalonia.sln`, and `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"`.

## Locked User Intent
- The collapsed `Working` and `Compacted - <summary preview>` rows are only disclosure rows.
- Expanding a disclosure row must reveal the original transcript messages as normal message groups with role brackets, role/timestamp headers, markdown/code/link rendering, tool toggles, scoped copy/open actions, diagnostics, and message footers.
- There must be no overarching bordered bubble around expanded `Working` contents.
- Nested tool collapse remains valid: the high-level row can collapse multiple existing messages, and each revealed tool row can still collapse its own existing details.
- Do not redesign the transcript UI or replace existing message blocks with new summary cards.

## Findings
- The view model already preserved original hidden `OpenCodeMessage` objects for `Working` rows.
- The visual regression is the `OpenCodeControl.axaml` expanded `Working` template, which renders those messages through a separate compact mini-template inside a bordered detail region instead of the normal transcript message template.
- The `Compacted` row currently expands only the summary string, so it also needs to carry and reveal the original compaction-related messages it condensed.

## Implementation Plan
- Status: implemented.
- High-level collapse view items now expose normal `OpenCodeMessageViewItem` message models for expanded content.
- Compaction summary projection now carries the original compaction-related messages so expansion can reveal the compaction marker, summary message, and deterministic synthetic/replay prompts represented by the compacted row.
- Expanded `Working` rows use an unbordered nested message stack bound to the normal transcript item template, preserving the existing message group, bracket, block, footer, diagnostic, copy/open, and nested tool UI.
- Expanded `Compacted` rows use the same original-message stack while preserving the compact collapsed row text and recall action.
- Tests now assert expanded rows expose nested message rails, message-level copy, tool-output copy, original compaction summary message groups, and no bordered high-level detail bubble.

## Validation Result
- `dotnet test tests\OpenCodeAvalonia.Controls.Tests\OpenCodeAvalonia.Controls.Tests.csproj --filter "TranscriptCollapsesCompletedRuntimeWorkBoundaryToWorkingRow|TranscriptProjectsCompactionBoundaryAsExpandableWorkingAndSummaryRows"` passed.
- `dotnet build OpenCodeAvalonia.sln` passed.
- `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` passed.
- `dotnet test tests\OpenCodeAvalonia.Controls.Tests\OpenCodeAvalonia.Controls.Tests.csproj --filter "Risk=TranscriptRendering|Risk=ControlRichSurface"` passed.

## Non-Goals
- Do not change deterministic runtime work-boundary detection.
- Do not infer collapse ranges from static transcript shape.
- Do not add host tool mediation or shell routing.
- Do not copy upstream TUI/app presentation code.
