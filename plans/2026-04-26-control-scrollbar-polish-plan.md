# Control Scrollbar Polish Plan

Date: 2026-04-26

## Status
- Status: implemented locally, validation passed
- Owner: current OpenCodeAvalonia task thread
- Branch: `ai/scrollbar-polish`
- Worktree: `C:\Users\operator\source\repos\worktrees\OpenCodeAvalonia-scrollbar-polish`
- Deliverable: non-overlapping, professionally styled scrollbar behavior for scroll surfaces inside the reusable control
- Verification: targeted controls tests, `dotnet build OpenCodeAvalonia.sln`, gated fast suite, and relevant `Risk=TranscriptScroll` slow tests

## Locked User Intent
- Scrollbars must not draw over transcript bubbles, timestamps, or the final line of horizontally scrolled code blocks.
- The reusable control should look like a polished desktop product, not a raw default control stack.
- The deep dive applies to scrollbars used inside `OpenCodeControl`, while preserving transcript bottom-follow, viewport anchoring, and density guardrails.

## Current Findings
- The main transcript scroll surface is the `ListBox#TranscriptItems` internal `ScrollViewer` in `OpenCodeControl.axaml`.
- Fenced markdown code blocks use a nested horizontal `ScrollViewer` inside the code-block template.
- The transcript already disables whole-transcript horizontal scrolling, which is correct; wide code should scroll only inside code blocks.
- Avalonia Fluent auto-hide overlay scrollbars are the likely source of content overlap because auto-hide scrollbars can draw over the content presenter instead of reserving a stable gutter.

## Xhigh Scrollbar Research Summary
- Modern productivity/chat/code surfaces should reserve a gutter for scrollbars when edge content, timestamps, action buttons, or code lines can reach the scrollbar edge.
- Overlay/auto-hide scrollbars can look clean in decorative panes, but they are risky in dense transcript and code surfaces because they obscure text and controls and make scroll affordances hover-dependent.
- Horizontal code scrolling is appropriate for fenced code blocks, but the horizontal scrollbar needs its own row/gutter or bottom padding so it never covers the last code line.
- Professional styling should be scoped, subtle, and accessible: low-chrome track, visible thumb, stronger hover/pressed state, usable hit target, and no heavy platform-default visual clash.

## Implementation Checklist
- [x] Set transcript scrolling to explicit vertical auto, horizontal disabled, and no auto-hide overlay so the scrollbar reserves space instead of covering right-edge content.
- [x] Set fenced code block horizontal scroll viewers to no auto-hide overlay so their bottom scrollbar reserves space below code lines.
- [x] Add scoped scrollbar brushes/styles in the control resources/styles to keep scrollbars visually aligned with the dark release UI.
- [x] Keep scroll changes declarative in XAML and avoid changing transcript follow/anchor code unless validation proves it is required.
- [x] Add tests proving the transcript and code scroll surfaces opt out of auto-hide overlay behavior.
- [x] Update durable control docs/current-state with the new scrollbar guardrail.

## Implementation Notes
- `OpenCodeControl.axaml` now sets `ScrollViewer.AllowAutoHide="False"`, explicit vertical auto scrolling, and horizontal disabled scrolling on `ListBox#TranscriptItems` so the transcript uses a stable right-side gutter instead of overlaying message content.
- Fenced code block scroll viewers now set `AllowAutoHide="False"` with localized horizontal auto scrolling and vertical scrolling disabled, reserving the horizontal scrollbar row below code content.
- The control resource scope now supplies dark scrollbar thumb, track, hover, pressed, and separator resources plus 14px scrollbar sizing and subtle margins, so scrollbars match the release-oriented charcoal UI without heavy chrome.
- `OpenCodeControl.axaml.cs` transcript follow and viewport-anchor logic was intentionally untouched.

## Validation Notes
- Run targeted tests for the new scrollbar assertions first.
- Run `dotnet build OpenCodeAvalonia.sln` after XAML/style changes.
- Run `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` for the fast suite.
- Run the relevant slow transcript scroll group because changing scroll viewer behavior can affect extents, viewport size, and bottom-follow anchoring.
- Targeted scrollbar assertion test passed: `dotnet test OpenCodeAvalonia.sln --filter "FullyQualifiedName~ControlScrollSurfacesReserveScrollbarGutters"`.
- Build passed: `dotnet build OpenCodeAvalonia.sln`.
- Gated fast suite passed: `dotnet test OpenCodeAvalonia.sln --no-build --filter "Speed!=Slow"`.
- Relevant slow risk groups passed: `Risk=TranscriptScroll` and `Risk=TranscriptRendering`.

## Open Questions
- Pixel-perfect scrollbar visuals remain review-driven; automated tests can prove non-overlay configuration and existing scroll behavior but not subjective polish.
