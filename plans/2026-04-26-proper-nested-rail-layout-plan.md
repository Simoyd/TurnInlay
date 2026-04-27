# Proper Nested Rail Layout Plan

## Status
- Status: implemented and validated
- Owner: OpenCode agent in `ai/proper-nested-rail-layout`
- Worktree: `C:\Users\operator\source\repos\worktrees\OpenCodeAvalonia-proper-nested-rail-layout`
- Scope: replace fragile negative-margin nested transcript layout with a proper full-width nested rail layout while preserving the current visual tier alignment

## Implementation Record
- Removed `OpenCodeControlTranscriptNestedRegionMargin` and the `-48` nested transcript escape from `OpenCodeControl.axaml`.
- Kept the existing six-column tier geometry, but changed message content so normal block content remains in column `5` while expanded `Working` and `Compacted` details render from named full-width nested hosts across all six columns.
- Kept recall actions aligned to the message content lane inside the full-width compaction detail host.
- Preserved short/long user bubble alignment by keeping text block role alignment inside the content lane.
- Changed synthetic `Working` and `Compacted` render state to expose assistant `Role` while keeping `ShowHeader = false`, so their rails use assistant coloring without adding headers.
- Strengthened `TranscriptProjectsCompactionBoundaryAsExpandableWorkingAndSummaryRows` to assert removal of the old negative nested-margin resource, non-negative visual margins, full-width detail-host origins, assistant-colored synthetic working rails, and hidden synthetic headers.

## Validation Record
- Passed: `dotnet test OpenCodeAvalonia.sln --filter "FullyQualifiedName~TranscriptProjectsCompactionBoundaryAsExpandableWorkingAndSummaryRows|FullyQualifiedName~TranscriptCollapsesCompletedRuntimeWorkBoundaryToWorkingRow|FullyQualifiedName~TranscriptUserTextBubblesRightAlignWhenShortAndUseAvailableWidthWhenLong"`
- Passed: `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"`
- Passed: `dotnet test OpenCodeAvalonia.sln --filter "Risk=TranscriptRendering"`
- Passed: `dotnet test OpenCodeAvalonia.sln --filter "Risk=ControlRichSurface"`

## User-Visible Problem
- Expanded `Compacted` rows should show three visible rail tiers:
  - outer `Compacted` rail
  - nested `Working` rail
  - nested original user/assistant message rails
- The current alignment looks correct, but the nested `Working` and original user/assistant rails are not visually visible inside the gray compacted region.
- The user explicitly wants to preserve the current alignment and fix visibility/root layout, not redesign spacing or change transcript hierarchy.

## Investigation Summary
- Three read-only xhigh investigations agreed this is not primarily a data/projection problem.
- `OpenCodeControlViewModel` projects the hierarchy correctly:
  - complete compaction boundaries become a synthetic `Compacted - <summary preview>` row
  - compacted details include original pre-compaction messages plus inserted nested synthetic `Working` rows
  - synthetic `Working` rows include original hidden messages through `OpenCodeWorkingSpanMessagePart`
  - nested compacted/working details recursively create `OpenCodeMessageViewItem` instances
- `TranscriptBracketColumn` is already correct:
  - `0` for single `CompactionSummary` rows
  - `2` for single `Working` rows
  - `4` for normal/original message rows
- The current visual problem is likely caused by the nested template being positioned with a negative margin from inside the parent content lane.

## Concrete Current-Code Evidence
- `src/OpenCodeAvalonia.Controls/OpenCodeControl.axaml` defines `OpenCodeControlTranscriptNestedRegionMargin` as `-48,0,0,0`.
- The transcript group grid uses `ColumnDefinitions="12,6,12,6,12,*"`; those fixed columns total `48` before the content lane.
- Expanded `Working` details currently reuse the top-level transcript item template with `ItemTemplate="{Binding #TranscriptItems.ItemTemplate}"` and apply the negative nested-region margin.
- Expanded `Compacted` details do the same through a nested detail stack and inner `ItemsControl`.
- That means nested message groups are arranged from inside column `5` and then pulled left by exactly `48` pixels so their brackets appear to align with the outer rail system.
- This produces the correct coordinates, but it makes nested rails paint outside their natural layout slot. Any generated presenter, ancestor, content background, or sibling overdraw can hide them while bounds-based tests still pass.
- Current tests prove rails exist, have positive bounds, and align numerically, but they do not prove rendered pixels are visible.

## Additional Role/Color Finding
- Synthetic `Working` and `Compacted` model messages are created with assistant role at the model level, but their render state currently exposes an empty display `Role` so headers stay hidden.
- The rail brush binds to `Role`, so synthetic rails can fall back to the generic gray role color instead of assistant green.
- The implementation should either:
  - keep `ShowHeader = false` while exposing an assistant rail role, or
  - introduce a separate rail/role brush property so hidden headers do not force fallback rail colors.

## Implementation Direction
1. Remove the negative-margin dependency for expanded nested transcript regions.
2. Preserve the exact six-column tier geometry: `12,6,12,6,12,*`.
3. Render expanded `Working` and `Compacted` details from a proper full-width nested transcript host, not by escaping left from the content lane.
4. Keep reusable transcript item UI as much as possible, but do not rely on `Margin=-48` to align nested rails.
5. Ensure nested host layout starts at the same coordinate origin as the parent transcript group, so `TranscriptBracketColumn` continues to produce the current alignment:
   - compacted rail leftmost
   - working rail one tier in
   - original user/assistant rails on the normal message column
6. Add or preserve rail contrast/backplate only as a secondary visibility aid; the root fix is proper layout, not stronger paint over a fragile negative-margin escape.
7. Keep user bubble alignment from the previous fix:
   - short user text bubbles right-align and shrink to content
   - long user prompts still use available width before wrapping
   - assistant/tool text remains left-aligned

## Likely XAML Shape
- Replace nested detail regions like this pattern:
  - current: nested `ItemsControl` inside the message content stack with `Margin={OpenCodeControlTranscriptNestedRegionMargin}`
  - target: a nested full-width host/grid that spans the transcript group width and contains the reused message template from a correct origin
- Practical options to evaluate during implementation:
  - Move the block content presenter into a grid that can host nested regions across all six transcript columns.
  - Introduce a dedicated nested transcript host control/template with the same six columns and no negative margin.
  - Use a separate nested item template if template reuse cannot be made correct without negative margins, but avoid divergent duplicated markup unless necessary.

## Files To Inspect/Touch
- `src/OpenCodeAvalonia.Controls/OpenCodeControl.axaml`
  - remove `OpenCodeControlTranscriptNestedRegionMargin` usage for nested transcript alignment
  - add proper nested full-width rail host/wrapper
  - preserve `TranscriptMessageGroup`, `TranscriptMessageBracket`, `TranscriptMessageRail`, `TranscriptTextBlock`, and existing role-alignment behavior
- `src/OpenCodeAvalonia.Controls/OpenCodeControlViewModel.cs`
  - preserve projection semantics and `TranscriptBracketColumn`
  - adjust synthetic rail role only if needed to make `Working` rail use assistant color while headers remain hidden
- `tests/OpenCodeAvalonia.Controls.Tests/OpenCodeControlTests.cs`
  - update existing compaction/working layout tests to fail if nested rails are only present by bounds but not hosted from the proper origin
  - assert no negative nested-region margin remains in representative resources/layout if practical
  - assert synthetic working rail role/color behavior if changed
- `docs/architecture/current-state.md`
  - update live truth after implementation
- `docs/reference/control-contract.md`
  - update transcript rendering rules after implementation
- This plan file should be updated from planned to complete with validation results.

## Test/Proof Requirements
- Focused tests:
  - `TranscriptProjectsCompactionBoundaryAsExpandableWorkingAndSummaryRows`
  - `TranscriptCollapsesCompletedRuntimeWorkBoundaryToWorkingRow`
  - `TranscriptUserTextBubblesRightAlignWhenShortAndUseAvailableWidthWhenLong`
- Add/adjust assertions to prove:
  - compacted, working, and normal message rails are all hosted from proper non-negative layout origins
  - nested working rail is visually represented between compacted and normal message rails
  - nested assistant/user rails align with normal top-level message rails where expected
  - synthetic working rail uses the intended visible role color without showing a header
- Relevant suites after implementation:
  - `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"`
  - `dotnet test OpenCodeAvalonia.sln --filter "Risk=TranscriptRendering"`
  - `dotnet test OpenCodeAvalonia.sln --filter "Risk=ControlRichSurface"`

## Non-Goals
- Do not change the accepted tier alignment.
- Do not redesign transcript spacing, density, or bubble alignment.
- Do not collapse/flatten messages differently.
- Do not introduce a canonical shell or host-owned transcript behavior.
- Do not duplicate large template blocks unless a smaller proper-layout wrapper cannot solve the negative-margin problem.

## Resume Notes After Chat Compaction
- Continue work in `C:\Users\operator\source\repos\worktrees\OpenCodeAvalonia-proper-nested-rail-layout` on branch `ai/proper-nested-rail-layout`.
- Start by re-reading `AGENTS.md`, then this plan, then inspect the current `OpenCodeControl.axaml` transcript template around `TranscriptItems`.
- Before editing, run:
  - `git rev-parse --show-toplevel`
  - `git branch --show-current`
  - `git status --short`
- The core task is to remove the negative-margin nested transcript rail alignment technique and replace it with a proper full-width nested layout that keeps the same rail columns.
