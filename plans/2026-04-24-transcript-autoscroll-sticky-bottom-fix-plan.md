# 2026-04-24 Transcript Autoscroll Sticky Bottom Fix Plan

## Status
Completed

## Problem Statement
Manual sample-host smoke still showed the transcript failing to stay pinned to the newest output during a long streaming/tool-output response, even after earlier bottom-lock hardening.

## Findings
- The scroll handler's previous-bottom calculation compared the current offset to the previous bottom, which can misclassify virtualized offset corrections after extent growth.
- A single queued follow pass can still run before Avalonia finishes virtualized layout and markdown/code-block extent recalculation.
- Direct return-to-bottom gestures can target the previous bottom while streaming/layout growth has already moved the true bottom lower.

## Assumptions
- The control should keep following only while bottom-lock is active or when the operator deliberately returns near the bottom.
- Upward scrolling should still unlock follow mode so readers can inspect earlier transcript content.
- No new host-facing API is needed; this remains control-owned presentation state.

## Work Board
- [x] status: done | owner: current task worktree | file scope: `src/OpenCodeAvalonia.Controls/OpenCodeControl.axaml.cs` | deliverable: sticky bottom-follow across virtualized layout corrections and delayed extent growth | verification: focused control tests plus full validation | blocker: none | done-when: transcript remains pinned while bottom-locked without stealing intentional upward scrolls
- [x] status: done | owner: current task worktree | file scope: `docs/architecture/current-state.md`, `docs/reference/control-contract.md`, this plan | deliverable: durable notes reflect the tightened behavior | verification: docs reviewed against implementation | blocker: none | done-when: bottom-lock behavior is accurately documented

## Implementation Notes
- Corrected previous-bottom detection to compare the previous scroll offset against the previous bottom.
- Added a small layout-follow budget so bottom-locked transcript updates can re-follow after delayed virtualized layout/extent recalculation.
- Preserved intentional upward-scroll unlock behavior, including large offset jumps used by scrollbar-style movement.
- Added previous-bottom and near-bottom relock handling so returning to the old bottom during active layout growth re-pins to the true current bottom.

## Validation Target
- `dotnet build OpenCodeAvalonia.sln`
- `dotnet test OpenCodeAvalonia.sln`

## Validation Results
- `dotnet test tests\OpenCodeAvalonia.Controls.Tests\OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~TranscriptAuto"` passed with `3` focused transcript auto-follow tests.
- `dotnet build OpenCodeAvalonia.sln` passed with `0` warnings and `0` errors.
- `dotnet test OpenCodeAvalonia.sln` passed with `99` total tests across core, runtime, controls, and sample-host test projects.
