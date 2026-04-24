# 2026-04-24 User Intent Transcript Scroll Lock Plan

## Status
Completed

## Problem Statement
Manual sample-host smoke still shows the transcript drifting upward and then staying above the newest output during long streamed/tool-heavy responses. The failure appears tied to virtualized layout or extent churn, but the user-facing bug is simpler: the transcript must stay at the bottom unless the operator explicitly scrolls upward.

## User Requirement
- Bottom follow is an explicit user-intent state, not a derived scroll-position state.
- The control must not interpret Avalonia/virtualization/layout scroll offset drift as operator intent.
- If the user has not performed an input action that scrolls upward from the bottom, any later non-bottom offset is wrong and must be forced back to the bottom.
- Virtualization bugs can be left for later unless they directly affect this bottom-follow guarantee.

## Findings From The Previous Fix
- The previous implementation still allowed non-input scroll offset movement to unlock or influence bottom-lock behavior.
- Layout-follow retries were bounded and conditional, so a later virtualization/extent correction could still leave the transcript above the newest output.
- Tests simulated direct offset changes as user movement, which reinforced the wrong model. Direct offset drift without user input should be treated as a control/layout problem and corrected while follow mode is active.

## Fix Plan
1. Replace position-derived unlock logic with input-gated unlock logic.
2. Capture transcript user scroll intent from wheel, keyboard navigation, and scrollbar/thumb-style pointer interaction.
3. Only unlock follow mode when a captured user scroll action produces upward movement away from the bottom.
4. Relock when a captured user scroll action returns to the bottom or invokes an end/downward-bottom gesture.
5. While follow mode is locked, force the transcript back to the bottom on transcript changes, scroll changes, and layout updates whenever it is not actually at the bottom.
6. Keep this internal to `OpenCodeControl`; do not add host-facing scroll APIs.
7. Update tests so non-user scroll drift no longer counts as opt-out, while explicit simulated user scroll still opts out.

## Work Board
- [x] status: done | owner: current task worktree | file scope: `src/OpenCodeAvalonia.Controls/OpenCodeControl.axaml.cs` | deliverable: user-input-driven bottom-follow state | verification: focused control tests plus full validation | blocker: none | done-when: layout/virtualization offset drift cannot disable bottom-follow
- [x] status: done | owner: current task worktree | file scope: `tests/OpenCodeAvalonia.Controls.Tests/OpenCodeControlTests.cs` | deliverable: regression tests for non-user drift vs explicit user scroll | verification: focused control test run plus full validation | blocker: none | done-when: tests encode the corrected user-intent contract
- [x] status: done | owner: current task worktree | file scope: `docs/architecture/current-state.md`, `docs/reference/control-contract.md`, this plan | deliverable: durable docs reflect user-input-gated scroll opt-out | verification: docs reviewed against implementation | blocker: none | done-when: docs no longer imply scroll position alone is user intent

## Implementation Notes
- `OpenCodeControl` now captures transcript scroll input from wheel events, transcript navigation keys, and scrollbar/thumb pointer interaction before allowing bottom-follow to unlock.
- `ScrollChanged` no longer treats raw offset movement as operator intent unless it follows captured transcript input.
- While bottom-follow is locked, transcript changes, layout updates, and scroll changes force the transcript back to the bottom whenever Avalonia reports a non-bottom offset.
- Direct non-user offset drift is covered by a regression test and is corrected back to bottom instead of disabling follow mode.

## Validation Target
- `dotnet test tests\OpenCodeAvalonia.Controls.Tests\OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~TranscriptAuto"`
- `dotnet build OpenCodeAvalonia.sln`
- `dotnet test OpenCodeAvalonia.sln`

## Validation Results
- `dotnet test tests\OpenCodeAvalonia.Controls.Tests\OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~TranscriptAuto"` passed with `4` focused transcript auto-follow tests.
- `dotnet build OpenCodeAvalonia.sln` passed with `0` warnings and `0` errors.
- `dotnet test OpenCodeAvalonia.sln` passed with `100` total tests across core, runtime, controls, and sample-host test projects.
