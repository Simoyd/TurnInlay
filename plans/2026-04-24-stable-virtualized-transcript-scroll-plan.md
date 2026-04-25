# Stable Virtualized Transcript Scroll Plan

## Status
- status: completed
- owner: current OpenCode agent thread
- branch: `ai/stable-virtualized-scroll`
- worktree: `C:\Users\operator\source\repos\worktrees\OpenCodeAvalonia-stable-virtualized-scroll`

## Problem
Long transcripts must stay virtualized at the top-level message bubble list, but scrolling must remain visually stable while messages contain variable-height markdown, tool details, reasoning, compaction markers, and expanding/collapsing tool output. The scrollbar must not visibly jump because virtualized rows are recreated with lost expansion state or because resize/reflow causes the reader's viewport to drift.

## Research Summary
- Avalonia `ItemsControl` does not virtualize by default; the current `ListBox` plus `VirtualizingStackPanel` is the correct baseline because it keeps message-bubble-level virtualization.
- Avalonia `ScrollViewer` exposes `Offset`, `Extent`, and `Viewport`, which are the testable proxies for scrollbar thumb position and scrollable size.
- Stock virtualizing panels estimate unrealized item heights, so fully eliminating extent refinement for arbitrary unknown item heights would require a custom height-aware virtualizing panel. That is higher-risk than this slice and should only follow if anchored stock virtualization still fails real sample-host use.
- Expansion state loss is a direct source of scrollbar instability because recycled or refreshed tool bubbles can reappear with different heights. Expansion state should be control-owned presentation state keyed by stable transcript detail identity, not embedded in runtime transcript parts.

## Decision
- Preserve `ListBox` plus `VirtualizingStackPanel`; do not replace the top-level virtualized message list.
- Add explicit viewport anchoring when the operator is not bottom-locked so resize, reflow, and expand/collapse do not move the reader away from the first visible message.
- Keep bottom-follow behavior only when the transcript is bottom-locked; resize and tail growth should recalculate the bottom and follow it.
- Persist tool detail expansion overrides as optional transcript presentation state on exported/imported snapshots. Persist only overrides, not defaults.
- Use stable, privacy-safe expansion keys that include message identity and call id when available; fallback keys hash detail identity instead of storing raw tool input.

## Implementation Checklist
- status: completed
- owner: current OpenCode agent thread
- file scope: `src/OpenCodeAvalonia.Core`, `src/OpenCodeAvalonia.Controls`, `tests`, `docs`
- deliverable: stable off-bottom viewport anchoring, bottom resize recalculation, snapshot presentation state, regression tests, documentation
- verification: `dotnet build OpenCodeAvalonia.sln`; targeted scroll/presentation-state tests; `dotnet test OpenCodeAvalonia.sln`
- blocker: none currently
- done-when: code, tests, docs, and local task-branch commit are complete

## Completion Notes
- Kept the top-level transcript as a virtualized `ListBox`/`VirtualizingStackPanel`; no nested or whole-transcript realization was introduced.
- Added off-bottom viewport anchoring keyed by first visible message so append, tail resize, detail expansion, and host resize/reflow preserve the reader's visible position.
- Kept bottom-lock behavior explicit: when locked, resize/reflow recalculates the bottom and follows it; when unlocked, layout changes do not snap the operator back to the tail.
- Added optional `OpenCodeTranscriptPresentationState` snapshot metadata for tool-detail expansion overrides.
- Replaced raw-input fallback expansion keys with privacy-safe message/ordinal/hash keys.
- Added headless regression tests for bottom resize, off-bottom append/tail resize, off-bottom resize anchoring, and snapshot round-trip of expansion state.
- Validation passed with `dotnet build OpenCodeAvalonia.sln` and `dotnet test OpenCodeAvalonia.sln`.

## Test Requirements
- Assert the transcript remains message-bubble-level virtualized with `VirtualizingStackPanel`.
- Assert bottom-locked resize and tail growth keep `Offset.Y` pinned to the recalculated bottom.
- Assert off-bottom appends and tail height changes do not change the operator's visible anchor.
- Assert off-bottom resize preserves the first visible message anchor and does not snap to bottom.
- Assert tool expansion overrides survive refresh, snapshot export/import, and virtualization recycle.
- Assert persisted fallback expansion keys do not include raw tool input.

## Residual Risk
Headless tests can lock `Offset`, `Extent`, `Viewport`, realized range, and visible anchor invariants. They cannot fully prove compositor-level thumb flicker, trackpad inertia, or one-frame visual jank in a real desktop shell; those remain candidates for a later sample-host visual smoke test if issues remain.
