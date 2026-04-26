# Working Block Original Detail Plan

Date: 2026-04-26

## Status
- Status: implemented locally on `ai/working-block-original-detail`.
- Owner: current OpenCodeAvalonia task thread.
- Branch: `ai/working-block-original-detail`.
- Worktree: `C:\Users\operator\source\repos\worktrees\OpenCodeAvalonia-working-block-original-detail`.
- Deliverable: keep deterministic prompt-to-final collapse rows, but make expanded `Working` rows render original hidden transcript messages and their tool detail surfaces instead of summary-only text rows.
- Validation target: focused control transcript tests, `dotnet build OpenCodeAvalonia.sln`, `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"`, and transcript/control slow risk groups if the expanded rendering path or scroll anchoring changes materially.

## Locked User Intent
- Keep the collapsed `Working` row placement and execution-time collapse behavior.
- Remove summary-like content inside expanded `Working` details.
- Expanded `Working` must show the original hidden messages in order, including tool usage details such as call id, status, input, output, error, metadata, and patch progress where those details exist.
- Nested detail levels are allowed and expected: the `Working` row is the first-level collapse; original tool detail rows inside it may keep their own expand/collapse state.
- Do not replace deterministic collapse with static transcript heuristics or global token guessing.

## Current Finding
- The current control projection creates a synthetic `oca-working:*` message whose `OpenCodeWorkingSpanMessagePart` contains `OpenCodeCollapsedTranscriptMessageViewItem` rows.
- `CreateCollapsedMessage` intentionally reduces each hidden message to `Role + Text`; for tool parts it uses only `Summary ?? Title ?? ToolName`.
- The runtime boundary facts are already deterministic enough for this correction. The bug is in the control-side working-span payload and expanded rendering, not in the runtime segment builder.

## Implementation Result
- Synthetic `Working` span parts now retain the original hidden `OpenCodeMessage` objects in deterministic boundary order.
- Expanded `Working` rows now render nested original transcript blocks from those messages, including text, reasoning, tool, compaction marker, child-session, and file blocks.
- Nested tool rows reuse the existing `OpenCodeToolDetailViewItem` model and toggle handlers, so original call id, title, status, input, output, error, details, external targets, and patch-progress fields remain available inside the expanded `Working` detail region.
- `Working` expansion keys stay unchanged, and nested tool expansion keys continue to use the original hidden message ids rather than synthetic working ids.
- Runtime work-boundary detection was not changed; this correction is limited to preserving and rendering original control-side content once deterministic boundaries already decide what is hidden.

## Validation Result
- `dotnet test tests\OpenCodeAvalonia.Controls.Tests\OpenCodeAvalonia.Controls.Tests.csproj --filter "TranscriptCollapsesCompletedRuntimeWorkBoundaryToWorkingRow|TranscriptProjectsCompactionBoundaryAsExpandableWorkingAndSummaryRows"` passed.
- `dotnet build OpenCodeAvalonia.sln` passed.
- `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` passed.
- `dotnet test tests\OpenCodeAvalonia.Controls.Tests\OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~ControlShowsThinRichSurfacesAndRespectsToggles|FullyQualifiedName~TranscriptRenderingUsesStableStackPanelForLongSessions"` passed.
- The broader slow filter `Risk=TranscriptRendering|Risk=TranscriptScroll|Risk=ControlRichSurface` exceeded the 240 second tool timeout before completion; the exact focused rendering tests above passed, and this slice did not change scroll anchoring logic.

## Implementation Plan

### Work Package 1: Preserve Original Hidden Messages
Status: implemented.

Scope:
- Change the synthetic working span part to carry the original hidden `OpenCodeMessage` objects instead of pre-collapsed display rows.
- Keep hidden message ids and ordering exactly as supplied by deterministic work-boundary facts.
- Keep final output, user prompts, pending questions, and approvals outside the hidden span rules already enforced by projection.

Validation:
- Existing projection tests still show prompt, `Working`, optional `Compacted`, optional `Working`, and final output in the same order.

### Work Package 2: Render Nested Original Blocks
Status: implemented.

Scope:
- Add a working-message view item that reuses the normal message render-state builder for each hidden original message.
- Render nested message roles and ordered blocks inside the expanded `Working` detail region.
- Support text, reasoning, tool, compaction marker, child-session, and file blocks without turning the detail area into a second top-level transcript stack.
- Reuse existing tool detail view models and toggle handlers so nested tools expose original title, call id, status, input, output, error, details, external targets, and patch progress.

Validation:
- Control tests expand `Working`, then expand a nested completed tool row and assert original input/output/detail fields are present rather than only the old summary text.

### Work Package 3: Expansion State And Fingerprints
Status: implemented.

Scope:
- Keep `Working` row expansion state on its existing stable `v1:working|...` key.
- Keep nested tool expansion state on the existing `v1:tool|message:<original message id>|...` keys, so original tool state does not depend on synthetic working message ids.
- Update render fingerprints to include the original hidden message content and relevant render options so cached rows refresh correctly.

Validation:
- Snapshot presentation-state tests continue to include working keys, and nested tool toggles remain stable across refresh.

### Work Package 4: Docs And Status
Status: implemented.

Scope:
- Update `docs/reference/control-contract.md` transcript rendering rules to clarify that `Working` expansion is a detail-preserving original-message projection.
- Update `docs/architecture/current-state.md` with live implementation truth.
- Leave product boundary unchanged: this remains reusable control presentation over normalized messages, not host tool mediation or shell routing.

Validation:
- Docs no longer claim `Working` rows reveal only operational summaries.

## Non-Goals
- Do not change runtime work-boundary detection in this slice unless implementation proves the normalized hidden-message facts are insufficient.
- Do not infer hidden ranges from role order, timestamp adjacency, text matching, or token counts.
- Do not add a host tool override/control seam.
- Do not copy upstream TUI/app presentation components.
- Do not make compaction recall the default expanded `Working` content.

## Test Matrix
- Focused control projection/rendering tests for non-compaction and compaction working spans.
- `dotnet build OpenCodeAvalonia.sln`.
- `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"`.
- Relevant slow risk groups if layout/scroll behavior changes beyond the working detail template.
