# 2026-04-24 Patch Progress Streaming Plan

## Status
Completed

## Why This Plan Exists
Operators can perceive `apply_patch` turns as frozen because upstream OpenCode streams tool input and then runs the file writes without per-file progress events. The control currently shows generic tool state, so a multi-file patch can look silent until the completed tool result appears.

This pass improves the reusable control's black-box operator surface by deriving and rendering a patch plan from the live `apply_patch` tool input while the tool is pending or running. It does not add a host tool override seam and does not require upstream source changes.

## Authority Inputs
- `AGENTS.md`
- `docs/architecture/current-state.md`
- `docs/architecture/product-boundary.md`
- `docs/reference/control-contract.md`
- current control/runtime code under `src/`
- current control tests under `tests/OpenCodeAvalonia.Controls.Tests`
- upstream `upstream/opencode/packages/opencode/src/tool/apply_patch.ts`

## Investigation Findings
- Upstream `apply_patch` parses all hunks, builds per-file metadata, asks for edit permission, applies each file change, formats/touches files, publishes file watcher/LSP notifications, then returns one final output summary.
- The existing runtime already applies live `message.part.updated` events for tool parts, so the control can see the pending/running tool input before the final tool output.
- Upstream does not currently emit a separate per-file write-progress event between permission approval and final tool success.
- The smallest repo-side improvement is to parse `patchText` from the normalized tool input in the control view-model and render a patch-specific progress card inside the existing tool-detail expander.

## Assumptions And Unknowns
Assumptions:
- showing the patch plan and current phase is enough to remove the perceived silent gap for this slice
- `apply_patch` input usually contains a JSON `patchText` field once the tool call is assembled or running
- partial pending input can be ignored until a parseable patch plan exists

Unknowns:
- whether a future upstream build will add true per-file progress events that should replace this derived plan
- whether users will want a compact top-toolbar patch file count later; this pass keeps the richer information in the transcript tool detail

## Implementation Scope
- Add internal control parsing for `apply_patch` tool input and patch envelope headers.
- Render a patch-progress section in transcript tool details with phase text, file count, additions/deletions, and affected files/actions.
- Keep pending/running patch details expanded by default through the existing active-tool behavior.
- Add focused control coverage for a running `apply_patch` message with multiple file operations.
- Update durable docs to describe the derived patch progress surface.

## Out Of Scope
- upstream OpenCode source changes
- a normalized host tool-control or host tool-progress API
- exact per-file completion percentages without upstream per-file progress events
- embedded diff viewer/editor surfaces

## Acceptance Criteria
- while an `apply_patch` tool is running, the transcript exposes a patch-specific progress summary derived from `patchText`
- the summary includes a clear phase such as `Applying patch`, affected file count, additions/deletions, and file operation rows
- normal non-patch tool detail rendering remains unchanged
- `dotnet build OpenCodeAvalonia.sln` passes
- `dotnet test OpenCodeAvalonia.sln` passes

## Work Board
- [x] status: done | owner: current task worktree agent | file scope: `src/OpenCodeAvalonia.Controls`, control tests | deliverable: derived patch progress UI | verification: `dotnet build OpenCodeAvalonia.sln`, `dotnet test OpenCodeAvalonia.sln`, focused control test coverage | blocker: none | done-when: running `apply_patch` tool details show useful patch progress before final output
- [x] status: done | owner: current task worktree agent | file scope: docs/current-state/control-contract/plan | deliverable: docs match landed behavior | verification: doc review | blocker: none | done-when: durable docs state this is a derived visibility surface, not host tool mediation

## Implementation Notes
- Added an internal `apply_patch` parser in the control view-model that extracts `patchText` from raw patch input or the normal JSON tool-input object.
- Derived patch progress now renders inside the existing transcript tool-detail expander with phase, file count, additions/deletions, and per-file action rows.
- The tool-detail header uses the patch summary while available, so a running patch reads as `Patch - Applying patch - <n> files, +x/-y` instead of a generic tool status.
- This stays visibility-only. It does not expose host tool override/control mediation and does not claim exact per-file completion because upstream does not emit that event shape today.
- Added focused control coverage for a running `apply_patch` tool message containing update/add/delete operations.

## Validation Results
- `dotnet build OpenCodeAvalonia.sln` passed.
- `dotnet test tests\OpenCodeAvalonia.Controls.Tests\OpenCodeAvalonia.Controls.Tests.csproj` passed.
- Final `dotnet test OpenCodeAvalonia.sln` passed.
- Earlier full-suite attempts hit two different runtime test timeouts, and each failing test passed when rerun directly; the final full-suite run passed with no failures.

## Residual Risks / Follow-ups
- The UI derives patch progress from the tool input, so it can show planned file operations and current phase but not exact per-file completion until upstream emits per-file write-progress events.
- If upstream later adds a dedicated patch-progress event or richer tool metadata during execution, prefer consuming that event over expanding this parser.
