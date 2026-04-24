# 2026-04-24 Tool Transcript Rendering Fix Plan

## Status
Completed

## Problem
During a real sample-host prompt that asked the agent to list parent-directory entries, live tool output appeared to render in the assistant transcript bubble, repeatedly replacing the visible chunk before the final assistant response arrived. This made the runtime/tool phase look like assistant text streaming into the wrong surface, and the completed tool surface was not obvious after the active toolbar chip disappeared.

## Investigation Summary
- Upstream OpenCode stores tool calls as `tool` parts on assistant messages, not as top-level messages with role `tool`.
- `OpenCodeRuntimeSession` preserves those parts as `OpenCodeToolMessagePart`, including status, call id, input, output/error, and details.
- `OpenCodeControlViewModel` currently uses `message.Role.ToString()` as the transcript display role for every message, so an upstream assistant message that contains only tool parts still renders with the `Assistant` role label, assistant colors, and assistant bubble framing.
- The control already has a transcript tool-detail expander, but it defaults collapsed. Pending/running tool output therefore has no always-visible in-transcript tool surface beyond the temporary active toolbar chip.
- Upstream `message.part.delta` events are text/reasoning deltas in the inspected `v1.14.22` source; tool status/output is surfaced through `message.part.updated` snapshots and normalized correctly by the runtime.

## Root Cause
This is primarily a control transcript presentation bug, not a raw runtime parsing bug. The normalized model distinguishes tool parts, but the view model collapses role presentation to the upstream message role. For tool-only assistant messages, that loses the tool boundary and makes incremental tool-part updates look like assistant bubble content being overwritten.

## Assumptions And Unknowns
Assumptions:
- Tool-only upstream assistant messages should present as tool transcript entries even though their normalized message role remains `Assistant` for contract fidelity.
- Mixed assistant messages that contain assistant text plus tool parts should remain assistant transcript entries with embedded tool details.
- Pending/running tool details should open by default so live tool state is visibly a tool surface while the tool is active.

Unknowns:
- Whether future upstream versions emit additional non-text `message.part.delta` fields for tool data. Current release evidence points to text/reasoning deltas only.
- Whether completed tool details should also stay expanded by default. This pass keeps completed/error tools collapsed to preserve the recent compact transcript direction.

## Implementation Plan
- Derive a display role in the control render state: tool-only messages render as `Tool`; normal/mixed messages keep their normalized role label.
- Add tool-specific bubble/role styling through the existing converters without changing the normalized public session contract.
- Open pending/running transcript tool details by default; keep completed/error details collapsed by default.
- Add control regression coverage for tool-only assistant messages so they no longer present as assistant transcript entries.
- Update durable docs to describe the tool-only transcript presentation rule.

## Acceptance Criteria
- A normalized assistant message containing only tool parts renders with display role `Tool`.
- Tool-only transcript entries use non-assistant tool styling while remaining left/stretch aligned.
- Pending/running tool detail expanders are expanded by default; completed tool expanders remain collapsed by default.
- Existing mixed assistant text/tool rendering still works.
- `dotnet build OpenCodeAvalonia.sln` and `dotnet test OpenCodeAvalonia.sln` pass.

## Validation Target
- `dotnet build OpenCodeAvalonia.sln`
- `dotnet test OpenCodeAvalonia.sln`

## Work Board
- [x] status: done | owner: current agent | file scope: runtime/control investigation plus upstream submodule evidence | deliverable: root cause isolated | verification: local code/upstream source reviewed | blocker: none | done-when: presentation-vs-runtime cause is explicit
- [x] status: done | owner: current agent | file scope: `src/OpenCodeAvalonia.Controls`, `tests/OpenCodeAvalonia.Controls.Tests` | deliverable: tool-only transcript display fix | verification: focused control tests | blocker: none | done-when: tool-only assistant messages display as tool entries
- [x] status: done | owner: current agent | file scope: docs/current plan | deliverable: durable docs aligned with new rendering rule | verification: doc review | blocker: none | done-when: control contract/current state mention tool-only presentation behavior
- [x] status: done | owner: current agent | file scope: solution | deliverable: final validation and commit | verification: build/test | blocker: none | done-when: task branch has one committed fix

## Implementation Notes
- `OpenCodeMessageRenderState` now derives a display role separate from the normalized message role. Assistant messages whose visible content is only tool parts display as `Tool`.
- Tool-role transcript entries use a tool-colored foreground/border/background through the existing message converters, without changing the normalized public session model.
- `OpenCodeToolDetailViewItem` now exposes `IsExpandedByDefault`; pending/running tool details open by default, while completed/error details stay collapsed by default.
- Added a control regression test for a tool-only upstream assistant message with a running `bash` tool part.

## Validation Results
- `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter ToolOnlyAssistantMessageUsesToolTranscriptPresentation` passed.
- `dotnet build OpenCodeAvalonia.sln` passed.
- `dotnet test OpenCodeAvalonia.sln` passed: Core `5`, Runtime `30`, Controls `53`, SampleHost `5`.

## Residual Risks / Follow-ups
- Manual GUI smoke against a real provider should still verify perceived behavior for long live command output.
- Future upstream releases may add non-text delta shapes for tool data; current `v1.14.22` evidence still points to tool state/output arriving through `message.part.updated` snapshots.
