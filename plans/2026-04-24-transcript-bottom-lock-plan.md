# 2026-04-24 Transcript Bottom Lock Plan

## Status
Completed

## Problem
The transcript should stay pinned to the newest output whenever the operator is already at the bottom, including streaming text growth, tool-output expansion, virtualization/layout extent changes, and cases where the operator scrolls back to the bottom while a run is active.

The current behavior is too fragile because bottom-follow is updated from scroll position alone. Programmatic scrolls can be misread as operator intent, and later extent growth can leave the view above the true bottom even though the operator never opted out.

## Assumptions And Unknowns
Assumptions:
- The control owns transcript scroll state; hosts should not need to add special scroll calls when new transcript nuances are introduced.
- Operator intent is simple: scrolling upward unlocks bottom follow, returning to the bottom locks it again.
- Programmatic follow operations must not disable bottom lock.
- Tail updates and layout/extent changes should re-pin while bottom lock is active.

Unknowns:
- Avalonia may emit delayed scroll events after virtualization/layout work, so the implementation should tolerate multiple extent changes instead of depending on one immediate scroll call.
- Headless tests approximate operator scroll with direct offset changes rather than real wheel/scrollbar input.

## Implementation Scope
- Make the control track an explicit bottom-lock intent flag rather than treating every scroll position change as follow-mode authority.
- Suppress classification of control-initiated `ScrollIntoView` and `ScrollToEnd` calls.
- Requeue bottom-follow when the scroll extent or viewport changes while bottom lock is active.
- Keep unlocked behavior when the operator scrolls upward away from the bottom.
- Relock when the operator scrolls back to the bottom.
- Add focused control tests for streaming/tail growth and relocking during an active transcript.
- Update durable docs for the tightened transcript scroll contract.

## Out Of Scope
- New public host-facing scroll APIs.
- Non-transcript shell scrolling behavior.
- Replacing the current virtualized `ListBox` transcript surface.

## Acceptance Criteria
- Starting at the bottom keeps the transcript pinned during appended messages and tail text growth.
- Programmatic bottom-follow never disables itself because of its own scroll operations.
- Scrolling upward preserves the reader's position while new output arrives.
- Scrolling back to the bottom re-enables lock so later output stays pinned.
- Documentation states the bottom-lock contract clearly enough that future transcript features do not need bespoke scroll handling.

## Validation Target
- `dotnet build OpenCodeAvalonia.sln`
- `dotnet test OpenCodeAvalonia.sln`

## Work Board
- [x] status: done | owner: current task worktree | file scope: `src/OpenCodeAvalonia.Controls/OpenCodeControl.axaml.cs` | deliverable: explicit bottom-lock transcript follow behavior | verification: control tests | blocker: none | done-when: bottom lock survives programmatic follow and extent changes
- [x] status: done | owner: current task worktree | file scope: `tests/OpenCodeAvalonia.Controls.Tests/OpenCodeControlTests.cs` | deliverable: regression coverage for locked, unlocked, and relocked transcript scrolling | verification: `dotnet test` | blocker: none | done-when: tests cover user returning to bottom mid-run
- [x] status: done | owner: current task worktree | file scope: `docs/reference/control-contract.md`, `docs/architecture/current-state.md` | deliverable: durable docs for bottom-lock contract | verification: docs reviewed against implementation | blocker: none | done-when: docs no longer imply feature-specific scroll calls are required

## Implementation Notes
- Replaced position-only follow bookkeeping with an explicit transcript bottom-lock flag.
- Control-initiated `ScrollIntoView` and `ScrollToEnd` operations no longer classify as operator scroll intent.
- Upward operator movement away from the bottom unlocks follow mode.
- Returning to the bottom relocks follow mode, including the case where output/layout growth moves the true bottom while the operator is scrolling down.
- Extent or viewport changes while bottom lock is active requeue a bottom-follow pass so streaming tail text, tool details, and virtualized layout changes remain pinned.

## Validation Results
- `dotnet test tests\OpenCodeAvalonia.Controls.Tests\OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~TranscriptAutoFollowsOnlyWhileUserRemainsAtBottom"` passed.
- `dotnet build OpenCodeAvalonia.sln` passed.
- `dotnet test OpenCodeAvalonia.sln` passed.
