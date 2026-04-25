# Inline Run Indicator Plan

## Goal
Move the busy thinking/tool-running presentation out of the bottom composer-adjacent strip and into the active assistant/tool transcript item, directly above transcript message actions.

## Assumptions
- The indicator remains control-owned presentation state and does not change public host-facing APIs.
- The active inline host is the latest assistant or tool transcript item while the session is initializing, running, waiting for tools, or cancelling.
- If no assistant/tool transcript item exists yet, no fallback strip is shown; the composer and toolbar state still expose run status.

## Checklist
| status | owner | file scope | deliverable | verification | blocker | done-when |
| --- | --- | --- | --- | --- | --- | --- |
| completed | OpenCode | `src/OpenCodeAvalonia.Controls` | Inline indicator state and XAML placement | `dotnet build`; `dotnet test` passed | none | indicator renders in active transcript bubble above actions |
| completed | OpenCode | `tests/OpenCodeAvalonia.Controls.Tests` | Placement/animation regression coverage | targeted controls tests and full `dotnet test` passed | none | test asserts inline indicator and no bottom strip |
| completed | OpenCode | `docs/reference`, `plans` | Durable behavior notes | doc review | none | docs describe inline run indicator behavior |
| completed | OpenCode | repo | Build, test, commit | `dotnet build`; `dotnet test` passed after one transient headless scroll-test rerun | none | committed task branch |

## Execution Notes
- Keep the change narrow: reuse the existing view-model thinking text/dots and timer, but project it onto the latest assistant/tool message.
- Do not add host-facing configuration or runtime contract changes.
- `dotnet build OpenCodeAvalonia.sln` passed.
- First full `dotnet test OpenCodeAvalonia.sln` run hit `ReasoningTraceExpansionPausesTranscriptAutoFollow`; rerunning that test with the changed indicator test passed, and the subsequent full solution test run passed.
