# Assistant Copy Action Alignment Plan

Date: 2026-04-26

## Status
- Status: implemented locally on `ai/fix-assistant-copy-actions`.
- Owner: current OpenCodeAvalonia task thread.
- Branch: `ai/fix-assistant-copy-actions`.
- Worktree: `C:\Users\operator\source\repos\worktrees\OpenCodeAvalonia-assistant-copy-actions`.
- Deliverable: keep message-level copy/retry/open controls visually attached to the assistant or user message content they operate on.
- Validation target: focused control layout/action tests, `dotnet build OpenCodeAvalonia.sln`, and the fast suite unless blocked by timing.

## User Intent
- Basic assistant replies such as `pong` must still show the message-level copy action.
- Assistant message actions must align to the right edge of the visible assistant bubble/content instead of the far right edge of the full transcript lane.
- Copy-adjacent controls such as retry/open must stay in the same attached footer cluster.

## Findings
- Runtime parsing already assigns `OpenCodeMessageActionAvailability.Copy` to text-bearing messages, including simple assistant responses.
- The current XAML renders the footer after the message blocks with a fixed content-lane margin and a full-width `Grid`, so the action cluster right-aligns to the available transcript lane.
- On short assistant messages, the copy icon can be so far from the bubble that it appears missing; on wider assistant messages it is visibly detached from the bubble.
- The existing `MessageActionAlignmentConverter` does not solve the measured-width problem by itself; the footer needs to size itself from rendered message content, not just role.

## Implementation Result
- Added a small transcript-footer alignment panel that measures the visible content blocks for the same message and reports a desired width ending at the content edge.
- Kept the existing footer visuals, diagnostics popup behavior, message action commands, and action availability model.
- Named the relevant message content surfaces so the footer can measure text, tool, file, child-session, compaction, and expanded tool-detail content without relying on upstream runtime details.
- Added focused layout tests proving a short assistant copy action exists and that assistant copy clusters align with the right edge of the rendered bubble/content.
- Updated durable transcript rendering docs without changing public control APIs.

## Validation Result
- `dotnet test tests\OpenCodeAvalonia.Controls.Tests\OpenCodeAvalonia.Controls.Tests.csproj --filter "TranscriptMessageActionsPutRetryOnUserMessageAndCopyAtBottom|ShortAssistantResponseShowsCopyActionAlignedToBubble"` passed.
- `dotnet build OpenCodeAvalonia.sln` passed.
- `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` passed.
- `dotnet test OpenCodeAvalonia.sln --filter "Risk=ControlRichSurface"` passed for the matching controls tests; other projects reported no matching tests for that filter.

## Non-Goals
- Do not change runtime action availability or upstream parsing semantics.
- Do not redesign the transcript rail/bracket layout.
- Do not make actions hover-only or move them into host-owned shell chrome.
- Do not add new public control APIs.
