# Code Block Bottom Clipping Fix Plan

Date: 2026-04-24

## Problem
- A tall fenced code block in the transcript can appear cut off at the bottom of the visible control.
- The screenshot shows the code block content continuing below the viewport after the transcript should have followed to the newest assistant output.

## Assumptions And Unknowns
- The markdown parser is still producing the expected code-block lines; the failure is expected to be layout/scroll timing rather than content loss.
- The issue is most visible when a code block is the tail of the latest assistant message and its realized visual height grows after the first transcript auto-follow pass.
- This pass should not change the public control contract or add host-facing APIs.

## Plan
- Inspect the markdown code-block template, transcript virtualization, and auto-follow logic.
- Add focused coverage for a tail assistant markdown message containing a tall fenced code block.
- Make transcript auto-follow resilient to late layout/extent growth so the newest code-block lines are reachable and visible when the operator is already at the bottom.
- Keep the fix in `src/OpenCodeAvalonia.Controls` and update contract/current-state docs only for implementation truth.
- Validate with the focused controls tests, then the standard solution build/test path.

## Checklist

| Status | Owner | File scope | Deliverable | Verification | Blocker | Done when |
| --- | --- | --- | --- | --- | --- | --- |
| completed | OpenCode | `src/OpenCodeAvalonia.Controls`, `tests/OpenCodeAvalonia.Controls.Tests` | Bottom-follow fix for tall code blocks | focused control test passed | none | test proves the tail code line is not below viewport |
| completed | OpenCode | `docs/architecture/current-state.md`, `docs/reference/control-contract.md` | Durable docs update if behavior changes | doc review | none | docs mention resilient code-block tail follow |
| completed | OpenCode | `src/OpenCodeAvalonia.Controls`, docs, tests | Integrated latest `origin/dev` bottom-lock work and preserved code-block regression coverage | merge conflict review plus post-integration validation passed | none | bottom-lock implementation remains the base and code-block clipping coverage remains present |
| completed | OpenCode | solution | Build/test validation | `dotnet build OpenCodeAvalonia.sln`, `dotnet test OpenCodeAvalonia.sln` passed | none | validation result recorded |

## Validation Record
- `dotnet test tests\OpenCodeAvalonia.Controls.Tests\OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~TranscriptAutoFollowsWhenTailCodeBlockExpandsAfterLayout"` passed.
- `dotnet build OpenCodeAvalonia.sln` passed.
- `dotnet test OpenCodeAvalonia.sln` passed.
- After `origin/dev` advanced to `823e9c4`, the task branch merged that bottom-lock work, resolved the transcript/docs conflicts by keeping the broader bottom-lock implementation and preserving this task's tall markdown code-block regression coverage, then re-ran validation.
- `dotnet test tests\OpenCodeAvalonia.Controls.Tests\OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~TranscriptAutoFollows"` passed after integration.
- `dotnet build OpenCodeAvalonia.sln` passed after integration.
- `dotnet test OpenCodeAvalonia.sln` passed after integration.
- After `origin/dev` advanced again with README-only positioning work, the task branch merged the latest tip and `dotnet build OpenCodeAvalonia.sln` plus `dotnet test OpenCodeAvalonia.sln` passed again.
