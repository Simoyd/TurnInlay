# Composer Two-Stage Selector Layout Plan

Date: 2026-05-21

Status: Implemented and validated in task worktree; awaiting local task-branch commit.

## User Request

Refine the compact composer layout after the icon/chevron pass:

- Keep the primary agent selector and model/run-target selector on the same row when they fit.
- Only split primary agent and model/run-target onto separate rows once they no longer fit together.
- When they split, keep the selector rows right-aligned.
- Preserve the existing first compact stage where Send/Stop fold into the prompt-side primary rail.

## Current Code Facts

- `ComposerPromptLayoutPanel` owns composer prompt/action measurement and arrangement in `src/OpenCodeAvalonia.Controls/OpenCodeControl.XamlHelpers.cs`.
- The previous compact follow-up forced `Attach + Agent` onto the first secondary row and `RunTarget` onto the second row whenever compact mode was active.
- This task narrows the split trigger to the selector pair itself: compact mode can start with Send/Stop in the right rail while Agent and RunTarget remain together.

## Acceptance Criteria

- In prompt-visible compact mode, Send/Stop still fold to the primary rail beside the prompt.
- If Agent and RunTarget fit on the secondary row, they remain side-by-side and right-aligned as a selector group.
- If the selector group cannot fit, Agent and RunTarget wrap in order onto separate right-aligned rows.
- Attach remains ordered before the selector group and never overlaps it.
- Wide and prompt-hidden layout behavior remains unchanged.

## Implementation Notes

- Update compact-only secondary-row measurement and arrangement together.
- Preserve existing `ArrangeHorizontalWrapped(..., alignRight: true)` behavior for split selector rows.
- Avoid new public API, new styled properties, or sample-host-specific layout work.

## Validation Plan

- Focused tests for compact secondary action layout.
- `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"`.
- `dotnet test OpenCodeAvalonia.sln --filter "Risk=ControlRichSurface"` because the touched code affects rich control display surfaces.
- Manual UI validation remains not run unless explicitly authorized.

## Manual Blocker And Bypass Ledger

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| None | None | None | None | None | Not needed | Clear | Continue |

## Flat Done Ledger

| Done | Evidence |
| --- | --- |
| Created follow-up task worktree. | Worktree `/home/operator/source/repos/worktrees/OpenCodeAvalonia-two-stage-composer-controls`, branch `ai/two-stage-composer-controls`. |
| Inspected compact composer implementation and tests. | Reviewed `ComposerPromptLayoutPanel` and compact composer tests. |
| Implemented two-stage selector wrapping. | Compact secondary row now keeps Agent+RunTarget together while they fit and uses right-aligned wrapping only when they do not. |
| Updated focused compact layout tests. | `ComposerCompactSecondaryActionsKeepAgentAndRunTargetTogetherWhenTheyFit` and fallback wrapping assertions cover the refined behavior. |
| Ran docs/source hygiene checks. | `git diff --check` and Markdown conflict-marker scan passed. |
| Ran focused compact composer validation. | `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~ComposerMovesPrimaryActionsToRightRailWhenNarrow|FullyQualifiedName~ComposerCompactSecondaryActionsKeepAgentAndRunTargetTogetherWhenTheyFit|FullyQualifiedName~ComposerCompactSecondaryActionsPreserveOrderWhenAttachAndAgentCannotFit|FullyQualifiedName~ComposerPromptHiddenActionsWrapWithoutOverlapWhenNarrow"` passed. |
| Ran fast suite validation. | `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` passed. |
| Ran risk-targeted validation. | `dotnet test OpenCodeAvalonia.sln --filter "Risk=ControlRichSurface"` passed. |
| Preserved manual UI boundary. | No DebugHost, Zellij, sample, GUI, or app launch command was run. |
