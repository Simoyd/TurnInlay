# Compact Tier Layout Plan

## Status
- Status: complete
- Owner: OpenCode agent in `ai/compact-tier-layout`
- Scope: compact command composer behavior, compact/working transcript projection, transcript bracket and width layout, tests, and docs

## Problem
- Typing `/compact` in the composer dispatches a runtime action but leaves the draft visible until the action finishes.
- Completed compact projections render pre-compact `Working`, `Compacted`, and post-compact `Working` as sibling rows instead of making the compacted row own the pre-compact transcript it summarized.
- Expanded nested transcript tiers do not communicate the intended hierarchy clearly enough: `Compacted` should contain `Working`, and `Working` should contain normal message groups.
- Transcript message groups are constrained toward the middle/right by max-width and role alignment rules, so assistant and user content cannot start at the control's left edge or use the full available width when needed.

## Implementation Plan
1. Clear exact runtime-action slash commands from the composer immediately after a successful command classification, while preserving normal prompt behavior for slash text with arguments or disabled capabilities.
2. Rework completed compaction projection so the `Compacted - <summary preview>` row owns the pre-compaction transcript messages, with pre-compaction operational spans represented as nested `Working` rows.
3. Keep post-compaction operational work as the existing sibling `Working` row after the compacted row so the visible live tail remains readable.
4. Align transcript brackets by tier: compacted bracket at the outer tier, working bracket one level in, and normal message brackets on the shared message column inside those regions.
5. Remove role-based transcript max-width/right alignment so user and assistant groups are left aligned, stretch to available width, and wrap across the full control width when content requires it.
6. Add focused control tests for immediate `/compact` draft clearing, compacted-with-working nested projection, and left-edge/full-width layout containment.
7. Update durable docs with the new transcript collapse and layout behavior.

## Assumptions
- `Compacted - <summary preview>` remains the deterministic collapsed row label.
- Expanding a compacted row should reveal original transcript UI, not a separate summary-only detail bubble.
- The compaction summary text remains available through the compacted view item for copy/readback and recall affordances, even when expanded content focuses on original transcript messages.

## Validation
- Passed: `dotnet test "tests\OpenCodeAvalonia.Controls.Tests\OpenCodeAvalonia.Controls.Tests.csproj" --filter "ComposerClearsExactRuntimeActionSlashCommandBeforeActionCompletes|TranscriptProjectsCompactionBoundaryAsExpandableWorkingAndSummaryRows"`
- Passed: `dotnet test "tests\OpenCodeAvalonia.Controls.Tests\OpenCodeAvalonia.Controls.Tests.csproj" --filter "ComposerTransactionsPreserveDraftAndAttachmentsOnFailureAndClearOnSuccess|ComposerClearsExactRuntimeActionSlashCommandBeforeActionCompletes|TranscriptProjectsCompactionBoundaryAsExpandableWorkingAndSummaryRows"`
- Passed: `dotnet test "tests\OpenCodeAvalonia.Controls.Tests\OpenCodeAvalonia.Controls.Tests.csproj" --filter "TranscriptProjectsCompactionBoundaryAsExpandableWorkingAndSummaryRows|TranscriptMessageGroupsUseRailInsteadOfOuterBubbleCard|ControlLayoutKeepsFooterAndComposerContainedAtDesktopAndNarrowWidths"`
- Passed: `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"`
- Passed: `dotnet test OpenCodeAvalonia.sln --filter "Risk=ControlRichSurface"`
- Passed: `dotnet test OpenCodeAvalonia.sln --filter "Risk=TranscriptRendering"`
