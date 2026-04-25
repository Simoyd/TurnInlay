# 2026-04-24 Transcript Scroll Virtualization Stability Plan

## Status
Completed

## Why This Plan Exists
Dragging the transcript scrollbar in long conversations can become glitchy because the transcript is virtualized, message rows have variable heights, and live streaming/tool/markdown updates can change realized item heights while the operator is scrolling. This plan records the investigation and cleanup pass for making operator scroll intent stronger than bottom-follow correction.

## Authority Inputs
- `AGENTS.md`
- `docs/architecture/current-state.md`
- `docs/reference/control-contract.md`
- `src/OpenCodeAvalonia.Controls/OpenCodeControl.axaml`
- `src/OpenCodeAvalonia.Controls/OpenCodeControl.axaml.cs`
- `src/OpenCodeAvalonia.Controls/OpenCodeControlViewModel.cs`
- `tests/OpenCodeAvalonia.Controls.Tests/OpenCodeControlTests.cs`

## Assumptions And Unknowns
Assumptions:
- The virtualized `ListBox`/`VirtualizingStackPanel` path remains the right baseline for long transcripts.
- The control should keep bottom-follow for active output only while the operator is intentionally at the bottom.
- Explicit operator scroll gestures should suspend follow correction, including scrollbar/thumb gestures, wheel input, and keyboard scroll input.
- Layout and extent changes caused by markdown, code blocks, tool expanders, and delayed virtualization realization should not be treated as operator opt-in to bottom-follow.

Unknowns:
- Avalonia's exact pointer-capture routing can vary by template/platform, so the implementation should not depend solely on pointer release; it also needs an idle fallback.
- Full manual smoothness still needs a real desktop sample-host smoke with many messages because headless tests cannot fully reproduce pointer capture and mouse-drag feel.

## Investigation Findings
- The previous scroll policy used a six-event user-scroll budget, which was fragile when virtualization generated extra `ScrollChanged` events during extent corrections.
- The previous near-bottom heuristic could relock follow mode when the operator dragged downward but had not actually reached the bottom, causing surprise snaps.
- `LayoutUpdated` and `ScrollChanged` could queue bottom-follow while a scrollbar thumb drag was still active.
- `ScrollIntoView(last)` plus `ScrollToEnd()` is still useful for bottom-follow, but only when follow mode is truly active and no user gesture is in progress.
- In-place message mutations are correct for avoiding collection resets, but they still remeasure realized variable-height rows; scroll policy must assume extent corrections happen after content changes.

## Implementation Scope
- Replace fixed-budget user-scroll inference with explicit active user-scroll gesture tracking.
- Suppress queued bottom-follow while user scroll input is active.
- Invalidate stale queued follow work when user scroll input starts.
- Remove the broad near-bottom relock heuristic.
- Relock only when the transcript is actually at bottom or when the operator reaches the bottom captured at the start of the gesture, allowing virtualization extent corrections to settle through the normal follow path.
- Add focused regression coverage for near-bottom user scrolling so new output does not snap to bottom until actual bottom return.

## Out Of Scope
- Replacing the virtualized transcript control.
- Adding a separate scroll-to-bottom button or host-facing scroll API.
- Reworking markdown/code rendering or tool expander state beyond scroll-policy stabilization.
- Introducing embedded editor/browser/viewer surfaces.

## Work Board
- [x] status: done | owner: coordinator with 3 xhigh read-only subagents | file scope: scroll handlers, virtualization, tests | deliverable: root-cause findings | verification: subagent findings synthesized | blocker: none | done-when: likely causes and safe fix shape are documented
- [x] status: done | owner: implementation agent | file scope: `OpenCodeControl.axaml.cs` | deliverable: state-based user scroll gesture handling | verification: focused transcript controls tests | blocker: none | done-when: active user gestures suppress auto-follow and stale follow work is ignored
- [x] status: done | owner: implementation agent | file scope: `OpenCodeControlTests.cs` | deliverable: near-bottom no-snap regression | verification: focused transcript controls tests | blocker: none | done-when: near-bottom user scroll remains unlocked until captured/actual bottom return
- [x] status: done | owner: implementation agent | file scope: docs/current state/control contract/this plan | deliverable: durable docs alignment | verification: doc review | blocker: none | done-when: transcript scroll semantics are reflected in docs
- [x] status: done | owner: implementation agent | file scope: solution | deliverable: full validation and local task-branch commit | verification: `dotnet build OpenCodeAvalonia.sln`; `dotnet test OpenCodeAvalonia.sln` | blocker: none | done-when: completed work is committed locally

## Validation Target
- `dotnet test tests\OpenCodeAvalonia.Controls.Tests\OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~Transcript"`
- `dotnet build OpenCodeAvalonia.sln`
- `dotnet test OpenCodeAvalonia.sln`

## Validation Results
- Focused transcript controls tests passed after the first correction pass.
- `dotnet build OpenCodeAvalonia.sln` passed.
- `dotnet test OpenCodeAvalonia.sln` passed.
