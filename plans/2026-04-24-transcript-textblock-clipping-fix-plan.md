# 2026-04-24 Transcript TextBlock Clipping Fix Plan

## Status
Completed

## Problem
- A sample-host transcript screenshot shows markdown/code text being vertically cut off inside the reusable `OpenCodeControl` transcript surface.
- A previous pass fixed transcript bottom-follow when tall code blocks expand, but this symptom appears to be local text layout clipping in the rendered markdown/code-block visuals.

## Assumptions And Unknowns
- The normalized transcript content is present; the failure is visual measurement/line-height clipping, not runtime message loss.
- The fix should stay inside `src/OpenCodeAvalonia.Controls` and should not change public host-facing contracts.
- The most likely risk area is the code-block template because it renders syntax-highlighted token `TextBlock`s inside per-line horizontal item controls.
- If the investigation finds a broader transcript typography issue, prefer a narrow resource/style fix over view-model or contract changes.

## Plan
- Inspect the existing markdown/code-block template and focused control tests.
- Add focused regression coverage that asserts code-block text visuals reserve an explicit non-clipping line height.
- Apply the smallest template/style change needed to give markdown/code text enough vertical layout room.
- Update live docs only if implementation truth changes.
- Validate with focused controls tests, then `dotnet build OpenCodeAvalonia.sln` and `dotnet test OpenCodeAvalonia.sln`.
- Commit the completed task branch locally without pushing.

## Work Board

| Status | Owner | File scope | Deliverable | Verification | Blocker | Done when |
| --- | --- | --- | --- | --- | --- | --- |
| completed | OpenCode | `src/OpenCodeAvalonia.Controls/OpenCodeControl.axaml`, controls tests | Fix clipped code/text rendering | focused test plus solution build/test passed | none | code-block text has explicit safe line metrics and screenshot symptom is addressed |
| completed | OpenCode | `plans/2026-04-24-transcript-textblock-clipping-fix-plan.md`, docs if needed | Durable execution record | doc review | none | plan records implementation and validation results |

## Validation Results
- `dotnet test tests\OpenCodeAvalonia.Controls.Tests\OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~CodeBlockTextUsesExplicitNonClippingLineMetrics"` passed.
- `dotnet build OpenCodeAvalonia.sln` passed.
- `dotnet test OpenCodeAvalonia.sln` passed.
