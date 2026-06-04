# Sticky Message Copy Action Plan

Date: 2026-06-04

## Scope

Implement viewport-sticky per-message copy action placement for long transcript message bubbles in `OpenCodeControl` without adding host-shell assumptions, public APIs, global overlays, sample-host workarounds, or runtime behavior changes.

## Done Ledger

- [x] Create exclusive WSL task worktree from fetched `origin/dev` on `ai/sticky-message-copy`.
- [x] Inspect transcript layout, existing side action panel, transcript scroll tests, and transcript projection docs.
- [x] Update the internal message side action panel to track the transcript `ScrollViewer` and invalidate arrange on viewport/scroll changes.
- [x] Clamp message action Y during arrange like `position: sticky; bottom: 0`, bounded by the message template's own top/bottom lifecycle.
- [x] Add focused headless test coverage for sticky, natural bottom alignment, and scroll-off behavior.
- [x] Update transcript projection reference docs.
- [x] Run scoped validation and record exact results.

## Manual Blocker And Bypass Ledger

- Clear. No manual UI launch, provider credentials, sidecar artifact proof, or host/sample validation is required for this visual control-only change.

## Validation Plan

- Run the new focused control test by exact name.
- Run the fast suite: `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"`.
- Run matching transcript scroll risk validation: `dotnet test OpenCodeAvalonia.sln --filter "Risk=TranscriptScroll"`.

## Validation Results

- `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~LongMessageCopyActionSticksToTranscriptViewportUntilMessageBottomScrollsOff"`: passed after correcting local compile issues; final run passed 1/1.
- `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"`: passed; test projects reported 16 Core, 13 LspBroker, 187 ZellijSampleHost, 69 DebugHost, 317 Controls, and 510 Runtime tests passed.
- `dotnet test OpenCodeAvalonia.sln --filter "Risk=TranscriptScroll"`: passed; Controls risk group passed 16/16, other projects reported no matching tests.
- `git diff --check`: passed with no output.
