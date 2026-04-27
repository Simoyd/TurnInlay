# User Copy Action Drift Plan

Date: 2026-04-27

## Scope
- Investigate intermittent footer-owned copy action drift on user prompts while later prompts are running.
- Keep the fix inside the reusable control layout; do not change runtime message actions or public contracts.
- Preserve assistant bubble-attached copy rows and existing diagnostics/footer behavior.

## Findings
- Assistant copy rows are now hosted directly under assistant text bubbles, so the reported user-prompt drift points at the footer-owned action path.
- User prompt copy/retry/open actions still render in `MessageFooterRow`, a custom `MessageFooterAlignmentGrid` that sizes itself to the rendered content edge.
- `MessageFooterAlignmentGrid` currently recomputes its width from visible content descendants on every measure. If a later transcript update or running prompt invalidates layout while the original content target is temporarily unresolved, it falls back to its intrinsic button width.
- That fallback makes the footer action cluster appear at the left side of the transcript lane until the content target is resolved again.

## Implementation Checklist
- Cache the last resolved content-edge width per message id.
- Use that cached width when a subsequent layout pass cannot temporarily resolve content targets for the same message.
- Clear stale cache state when the grid is reused for another message.
- Add a headless regression test that first establishes user footer alignment, then removes the content target identity and proves the action cluster remains anchored to the cached content edge.
- Update durable transcript docs with the behavior lock.

## Validation Target
- Targeted controls regression test for user footer action alignment.
- `dotnet test tests\OpenCodeAvalonia.Controls.Tests\OpenCodeAvalonia.Controls.Tests.csproj --filter "UserPromptFooterActionsPreserveContentEdgeAlignmentWhenTargetTemporarilyUnresolved"`
- `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"`

## Implementation Result
- `MessageFooterAlignmentGrid` now caches the last resolved content-edge width for the active message id.
- When a later measure pass cannot temporarily resolve the visible content target for that same message, the footer uses the cached width instead of shrinking to the intrinsic copy/retry button width.
- The cache is cleared when the grid loses its message data context or is assigned a different message id, avoiding stale cross-message alignment.
- Added a headless regression test for user-prompt footer actions that forces target loss after initial layout and verifies the action cluster remains anchored to the original user bubble edge.
- Updated `docs/architecture/current-state.md` and `docs/reference/control-contract.md` with the behavior lock.

## Validation Result
- `dotnet test tests\OpenCodeAvalonia.Controls.Tests\OpenCodeAvalonia.Controls.Tests.csproj --filter "UserPromptFooterActionsPreserveContentEdgeAlignmentWhenTargetTemporarilyUnresolved"` passed.
- `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` passed.
