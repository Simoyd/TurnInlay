# 2026-04-24 Transcript Scrollbar Stability Lock Plan

## Status
Completed

## Why This Plan Exists
The transcript scrollbar must stay stable while an operator slowly scrolls long mixed output. The disruptive failure mode is variable-height rich transcript content being realized, resized, appended, or expanded while virtualization updates extent and offset under the operator.

## Authority Inputs
- `AGENTS.md`
- `docs/architecture/current-state.md`
- `docs/reference/control-contract.md`
- `plans/2026-04-24-transcript-scroll-virtualization-stability-plan.md`
- `plans/2026-04-24-stable-virtualized-transcript-scroll-plan.md`
- `plans/2026-04-24-transcript-expander-scroll-stability-plan.md`
- current `OpenCodeControl` implementation and control tests

## Assumptions And Unknowns
Assumptions:
- The reusable control owns transcript presentation stability; hosts should not need to compensate for transcript scroll behavior.
- Stability means no snap-to-tail or visible anchor jump while the operator is off-bottom, and reliable bottom-follow only when the operator is actually at the current bottom.
- Stability is the higher-priority user-facing behavior; variable-height virtualization can be reintroduced only if it can pass the 2050-item slow-scroll stability tests without extent or visible-anchor jumps.

Unknowns:
- Avalonia's virtualizing panel revised total extent as unrealized variable-height rows became measured, so this pass moved the transcript to a measured stack and locked visible-anchor and offset behavior rather than only scrollbar extent values.

## Use Cases To Lock
- 2050 mixed messages with short text, tall wrapped text, markdown headings/lists/code blocks, reasoning, tool details, compaction markers, files, and diagnostics.
- Slow user-controlled top-to-bottom scrolling through the long transcript.
- Bottom-locked append and streaming tail expansion/contraction.
- Off-bottom append below the viewport.
- Off-bottom streaming tail resize below the viewport.
- Host resize/reflow while bottom-locked.
- Host resize/reflow while off-bottom.
- Detail expander interaction while visible should pause bottom-follow and preserve the clicked detail anchor.
- Near-bottom scrolling should not relock until the operator reaches the current actual bottom.

## Implementation Plan
- Remove stale gesture-start bottom relock behavior so extent growth during slow scrolling cannot falsely snap back to the tail.
- Refresh the off-bottom viewport anchor when user scrolling settles.
- Prefer a stable visible anchor away from the top virtualization boundary when capturing off-bottom anchors.
- Replace the variable-height virtualizing transcript panel with a measured stack to remove realization-driven extent churn while preserving bounded rich render caches.
- Add a 2050-item mixed transcript fixture and focused headless tests for slow scrolling, off-bottom mutations, bottom lock, and host resize.
- Update current-state documentation with the hardened scroll stability guarantee.

## Validation Target
- `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~OpenCodeControlTests"`
- `dotnet build OpenCodeAvalonia.sln`
- `dotnet test OpenCodeAvalonia.sln`

## Work Board
- [x] status: done | owner: root implementation agent | file scope: `src/OpenCodeAvalonia.Controls/OpenCodeControl.*` | deliverable: stabilized off-bottom and bottom-lock scroll policy | verification: `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj` | blocker: none | done-when: slow scroll and mutation tests pass
- [x] status: done | owner: root implementation agent | file scope: `tests/OpenCodeAvalonia.Controls.Tests/OpenCodeControlTests.cs` | deliverable: 2050-item mixed transcript stability regression coverage | verification: `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj` | blocker: none | done-when: slow scroll, append, tail resize, bottom lock, and resize paths are covered
- [x] status: done | owner: root implementation agent | file scope: `docs/architecture/current-state.md`, this plan | deliverable: durable docs match implementation truth | verification: docs reviewed | blocker: none | done-when: docs describe the new locked stability coverage

## Implementation Notes
- Changed the transcript items panel from variable-height `VirtualizingStackPanel` to measured `StackPanel` because the 2050-item fixture reproduced scrollbar jumps from virtualization extent estimates.
- Removed stale gesture-start bottom relock logic; relock now depends on the current actual bottom.
- Kept off-bottom viewport anchors refreshed when user scrolling settles and made anchor lookup able to find a measured item even when it is temporarily outside the viewport.
- Added a deterministic 2050-item mixed transcript fixture covering short/tall text, markdown/code, reasoning, tools, files, compaction, and diagnostics.
- Added stress tests for slow user scrolling, off-bottom append/streaming tail resize, bottom-locked append/streaming tail resize, and host resize behavior.

## Validation Results
- `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~HugeMixedTranscript"` passed.
- `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj` passed.
- `dotnet build OpenCodeAvalonia.sln` passed.
- `dotnet test OpenCodeAvalonia.sln` passed.
