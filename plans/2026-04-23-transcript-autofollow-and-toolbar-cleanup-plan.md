# 2026-04-23 Transcript Autofollow And Toolbar Cleanup Plan

## Status
Completed

## Goal
Fix two release-UI regressions in `OpenCodeControl`: transcript output should keep following the bottom while the operator is already at the bottom, and the top toolbar should not display verbose tool summaries.

## Scope
- Add transcript auto-follow behavior that scrolls to the newest output when the user is already at the bottom.
- Stop auto-following after the user scrolls away from the bottom; resume only when the user scrolls back to the bottom.
- Remove visible verbose `ToolActivityItems` from the top toolbar while preserving the internal named control/binding for existing tests and future non-verbose use.
- Keep tool execution visibility in transcript/tool message surfaces rather than the session chrome.

## Work Board
- [x] status: done | owner: root implementation agent | file scope: `src/OpenCodeAvalonia.Controls/OpenCodeControl.axaml.cs` | deliverable: bottom-follow scroll behavior | verification: targeted control test | blocker: none | done-when: appended transcript output follows only while at bottom
- [x] status: done | owner: root implementation agent | file scope: `src/OpenCodeAvalonia.Controls/OpenCodeControl.axaml` | deliverable: toolbar no longer renders verbose tool summary chips | verification: control render test | blocker: none | done-when: top bar remains status/model chrome only
- [x] status: done | owner: root implementation agent | file scope: tests/docs | deliverable: regression coverage and durable docs | verification: build/test | blocker: none | done-when: docs match behavior

## Validation Results
- Targeted `TranscriptAutoFollowsOnlyWhileUserRemainsAtBottom` test passed.
- Full build/test results are recorded in the final response for this turn.

## Toolbar Decision
The top bar is now reserved for session identity, readiness/status, and compact runtime/model/variant selection. Verbose tool details belong in the transcript because they are part of the run narrative and can be long, multiline, and output-like.
