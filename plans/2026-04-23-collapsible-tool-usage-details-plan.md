# 2026-04-23 Collapsible Tool Usage Details Plan

## Status
Completed

## Goal
Make transcript tool usage behave like the existing reasoning section: compact by default, expandable on demand, and backed by a fuller detail model instead of a single pre-summarized string.

## Authority Inputs
- `AGENTS.md`
- `docs/architecture/current-state.md`
- `docs/architecture/product-boundary.md`
- `docs/reference/control-contract.md`
- current `OpenCodeControl` transcript rendering code
- current runtime tool-part parsing code

## Assumptions And Unknowns
Assumptions:
- The yellow/left-accent tool usage surface is the transcript tool-part card, not the compact active-only toolbar chips.
- The reusable control should own this rendering because transcript and tool-result visibility are product-control concerns.
- Host tool override/control mediation remains deferred; this work is visibility only.
- Existing normalized tool parts already carry output/error, and the runtime can preserve upstream input/detail payloads when they are present without adding an execution-control seam.

Unknowns:
- Exact upstream tool payload shapes can vary, so runtime parsing should tolerate `input`, `arguments`, `args`, `params`, or `parameters` at either the tool part or state level.
- Some historical or advanced host-provided sessions may only provide summary/error fields; the UI must still render useful collapsed rows for those cases.

## Scope
- Replace transcript `ToolSegments` string projection with structured tool view items.
- Preserve compact active-only toolbar chips unchanged.
- Render each tool item as an `Expander` with a concise header and detailed body.
- Include title, call id, status, input, output/summary, and error text when available.
- Add resilient runtime parsing for upstream tool input/details without changing v1 host tool policy.
- Update focused control/runtime tests and docs.

## Out Of Scope
- Host-side tool override/control mediation.
- Approval-policy changes.
- Tool execution changes in OpenCode runtime.
- Embedded file/editor/browser surfaces.
- A separate side panel or sample-host tool log.

## Acceptance Criteria
- Transcript tool usage is collapsible through an Avalonia `Expander`, matching the reasoning-section interaction pattern.
- Collapsed tool rows show enough context to identify the tool and status.
- Expanded tool rows show full normalized details available to the control, including input/output/error/call id.
- Runtime parser preserves available upstream input payloads as formatted detail text.
- Existing toolbar active tool chips remain active-only and compact.
- `dotnet build OpenCodeAvalonia.sln` and `dotnet test OpenCodeAvalonia.sln` pass.

## Work Board
- [x] status: done | owner: root implementation agent | file scope: docs/code inspection | deliverable: identify current string-only tool projection | verification: direct code review | blocker: none | done-when: implementation target is clear
- [x] status: done | owner: root implementation agent | file scope: `src/OpenCodeAvalonia.Core`, `src/OpenCodeAvalonia.Runtime` | deliverable: preserve tool input/details in normalized parts | verification: runtime tests | blocker: none | done-when: input/details survive parse into `OpenCodeToolMessagePart`
- [x] status: done | owner: root implementation agent | file scope: `src/OpenCodeAvalonia.Controls` | deliverable: collapsible structured transcript tool detail UI | verification: control tests | blocker: none | done-when: tool items render as expanders with detail properties
- [x] status: done | owner: root implementation agent | file scope: docs/plans/tests | deliverable: durable docs and validation record | verification: build/test output | blocker: none | done-when: current state and contract docs match landed behavior

## Validation Target
- `dotnet build OpenCodeAvalonia.sln`
- `dotnet test OpenCodeAvalonia.sln`

## Implementation Notes
- Added optional `Input` and `Details` fields to normalized `OpenCodeToolMessagePart` without changing host tool mediation policy.
- Updated `OpenCodeRuntimeSession` to preserve common upstream tool detail payloads from `input`, `arguments`, `args`, `params`, `parameters`, `description`, `metadata`, and `time` fields when present.
- Replaced transcript string-only `ToolSegments` with structured `OpenCodeToolDetailViewItem` entries.
- Rendered transcript tool usage through collapsed-by-default Avalonia `Expander` controls with title, call id, status, input, output, error, and metadata sections.
- Left compact active-only toolbar chips unchanged.

## Validation Results
- `dotnet build OpenCodeAvalonia.sln` passed.
- `dotnet test OpenCodeAvalonia.sln` passed.

## Residual Risks / Follow-ups
- Upstream tool payload shapes may expose additional fields later; the parser now covers the common argument/input aliases and metadata fields but should remain tolerant as new payload evidence appears.
- Tool output is still whatever upstream returns in `state.output`; this pass improves preservation and presentation but does not invent unavailable runtime data.
