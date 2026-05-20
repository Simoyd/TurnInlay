# Transcript Message Top Gap Plan

Date: 2026-05-20

## Status

- Phase: investigation and plan only; implementation intentionally not started per user request.
- Branch/worktree: `ai/message-spacing-plan` in `/home/operator/source/repos/worktrees/OpenCodeAvalonia-message-spacing-plan`.
- User request: investigate the apparent blank gap above each transcript message in the provided screenshot and create a Markdown plan to fix it, without implementing the fix.
- Current confidence: high after four read-only max-confidence review lanes agreed the spacing owner is the transcript template root margin and found no human-needed decision before implementation.

## Screenshot Observation

- The screenshot shows a visible vertical pause before the next message bubble/row, especially after the muted completed-turn footer text such as `build - openai/gpt-5.5/low`.
- The perceived gap reads as space above the following message, but the current template likely owns it as bottom margin after the previous message root.
- The target outcome should be a tighter transcript rhythm while preserving readable separation, completed-turn footer placement, role rail behavior, and side copy action alignment.

## Investigation Evidence

- `src/OpenCodeAvalonia.Controls/OpenCodeControl.axaml` renders each transcript item through `TranscriptMessageTemplate`.
- The template root is `StackPanel#TranscriptMessageRoot` with `Margin="{DynamicResource OpenCodeControlTranscriptGroupMargin}"`.
- `OpenCodeControlTranscriptGroupMargin` is currently `0,0,0,8` in `src/OpenCodeAvalonia.Controls/OpenCodeControl.Resources.axaml`, so every transcript message reserves 8 DIP below the whole root.
- Completed assistant turn footer text is a sibling after `Grid#TranscriptMessageGroup` inside the same root: `TextBlock#TurnFooterTextBlock` uses `OpenCodeControlMessageFooterContentLaneMargin`, currently `24,1,0,0`.
- Because the footer is below the group and the root margin is below the footer, footer-bearing assistant messages create this vertical sequence: message content -> 1 DIP footer top margin -> footer text height -> 8 DIP root bottom margin -> next message.
- Prior plan `plans/2026-05-01-turn-footer-root-row-plan.md` intentionally moved the completed-turn footer outside the rail group so the role rail does not extend through the footer. Any fix should preserve that separation.
- `OpenCodeControlTranscriptBracketMargin` is `0,3,0,3`; this trims/positions the rail inside the message group and is less likely to be the blank inter-message gap in the screenshot.
- `OpenCodeControlTranscriptBlockSpacing`, `OpenCodeControlTranscriptChildBlockSpacing`, and `OpenCodeControlMarkdownBlockSpacing` affect spacing inside a message bubble/group, not the main space between message roots.
- `ScrollViewer#TranscriptScrollViewer` and `ItemsRepeater#TranscriptItems` have no visible padding or item spacing resource in `OpenCodeControl.Styles.axaml`; the repeated item template appears to be the spacing owner.

## Max-Confidence Review Synthesis

Four read-only `investigate` review lanes were run on 2026-05-20 before implementation:

- UX/accessibility/perceived spacing lane: `session-id-0964`.
- Avalonia XAML/resource feasibility lane: `session-id-0963`.
- Validation/headless geometry proof lane: `session-id-0962`.
- Repo workflow/product-boundary/handoff lane: `session-id-0961`.

Synthesized defaults:

- Start with the smallest local resource fix: change `OpenCodeControlTranscriptGroupMargin` from `0,0,0,8` to `0,0,0,4`.
- Keep `OpenCodeControlMessageFooterContentLaneMargin` at `24,1,0,0` initially; reduce its top from `1` to `0` only if headless geometry still proves excessive footer-to-next-message rhythm.
- Do not edit `OpenCodeControlMessageFooterMargin`; it is not the active footer placement resource for the visible `TurnFooterTextBlock` path.
- Do not change `OpenCodeControlTranscriptBracketMargin`, projection/runtime code, view models, converters, public APIs, or Zellij SampleHost overrides for the first implementation pass.
- Treat final screenshot feel as optional manual confirmation after automated geometry passes; it is not needed to choose the initial 4 DIP default.

Synthesized material validation adjustment:

- Add one focused headless geometry test for transcript message spacing and include its exact name in focused validation.
- Because changing root message spacing can alter transcript extent, bottom-locking, and anchor preservation, run `Risk=TranscriptScroll` for future implementation validation in addition to build and fast tests.

Human-needed decisions before implementation: none.

True blockers or dangerous ambiguity: none.

## Scope

In scope for the future implementation:

- Tighten vertical spacing between transcript message roots so the next message no longer appears to float below a blank top gap.
- Preserve completed-turn footer content, eligibility, muted styling, and below-rail-group placement.
- Preserve message role rails, side copy action alignment, markdown bubble padding, and nested expanded `Working`/compaction detail behavior unless a focused test proves an unavoidable coupling.
- Keep the change in the reusable control layer under `src/OpenCodeAvalonia.Controls` if the investigation remains valid.

Out of scope:

- Do not change runtime message projection, `/turns` facts, metadata eligibility, sidecar behavior, or public contracts.
- Do not redesign transcript cards, composer, Zellij pane layout, archive/reopen, provider/account UI, or final parity behavior.
- Do not undo the footer-root-row decision by letting the role rail extend through completed-turn footer text.
- Do not use a Zellij SampleHost-only spacing workaround unless later evidence proves the reusable control is not the owner.

## Proposed Implementation Shape

1. Reconfirm the latest `OpenCodeControl.axaml` and `OpenCodeControl.Resources.axaml` before editing; this plan was written against `origin/dev` at `e3f5d23`.
2. Prefer a resource-only or narrowly local XAML fix first:
   - Reduce `OpenCodeControlTranscriptGroupMargin` from the current `0,0,0,8` to `0,0,0,4` as the conservative first pass.
   - Consider reducing `OpenCodeControlMessageFooterContentLaneMargin` top from `1` to `0` only if focused geometry still shows excessive footer-to-next-message rhythm.
3. If a single root margin cannot satisfy both footer and no-footer messages, split the spacing responsibility rather than adding projection behavior:
   - keep `TurnFooterTextBlock` close to the message content;
   - use one small inter-message bottom margin on the root;
   - add a separately named resource only if future maintainers need to reason about footer-vs-message gaps independently.
4. Avoid changing `OpenCodeControlTranscriptBracketMargin` as the first fix because that margin is rail-local and the screenshot symptom is inter-message whitespace.
5. Avoid new converters, new public APIs, or view-model properties unless XAML/resource-only proof cannot express the required conditional spacing.
6. Update any layout/resource assertions that intentionally lock current density values, but do not broaden tests to unrelated transcript/projection behavior.

## Acceptance Criteria

- The first visible transcript message starts without an unowned top gap beyond existing scroll/control padding.
- For a completed assistant turn followed by another message, the visible gap from the completed-turn footer bottom to the next message bubble/top row is tight and intentional, target range around 3-4 DIP.
- For messages without completed-turn footers, inter-message separation is still readable but smaller than the current 8 DIP root margin.
- `CompletedAssistantTurnShowsAgentAndConnectorModelFooter` continues to prove the footer is outside `TranscriptMessageGroup` and the role rail does not extend through the footer.
- Existing side-action tests continue to prove copy actions stay aligned to the message content edge/bottom.
- Nested expanded `Working` and compaction archive message templates retain compact spacing and do not introduce overlapping content.

## Validation Plan For Future Implementation

- Add or update focused headless geometry assertions in `tests/OpenCodeAvalonia.Controls.Tests`, preferably near `CompletedAssistantTurnShowsAgentAndConnectorModelFooter` or transcript layout tests:
  - measure footer bottom to following message text bubble top for a footer-bearing assistant turn followed by a user message;
  - measure no-footer message-to-message spacing;
  - measure first visible transcript item top against the transcript items host top so no new top padding is introduced;
  - keep the existing rail/footer separation assertion.
- Run focused controls tests:
  - `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~CompletedAssistantTurnShowsAgentAndConnectorModelFooter|FullyQualifiedName~TranscriptMessageSpacingIsTightBetweenFooterAndNextMessage|FullyQualifiedName~UserPromptSideActionsStayBesideContentEdge|FullyQualifiedName~ShortAssistantResponseShowsCopyActionBottomAlignedToBubble"`
- Because implementation would touch product control XAML/resources, run:
  - `dotnet build OpenCodeAvalonia.sln`
  - `dotnet test OpenCodeAvalonia.sln --filter "Risk=TranscriptScroll" -- RunConfiguration.MaxCpuCount=1`
  - `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -- RunConfiguration.MaxCpuCount=1`
- Use at least `600000ms` for focused/fast test commands and at least `1800000ms` for `Risk=TranscriptScroll`, matching `docs/playbooks/test-selection.md` timeout guidance.
- Run docs/code hygiene checks:
  - `git diff --check`
  - conflict-marker scan for changed files.
- Manual Windows/Zellij screenshot acceptance remains useful final visual evidence, but automated headless geometry should prove the structural gap is removed before asking for manual confirmation.

## Flat Done Ledger

| Item | Status | Evidence | Verification | Blocker |
| --- | --- | --- | --- | --- |
| Inspect transcript spacing owner | Done | `TranscriptMessageRoot` root margin and footer sibling placement identified in `OpenCodeControl.axaml`; spacing resources identified in `OpenCodeControl.Resources.axaml` | Source review | None |
| Preserve prior footer/rail decision in plan | Done | Plan routes around `plans/2026-05-01-turn-footer-root-row-plan.md` and keeps footer outside role rail group | Source/plan review | None |
| Create plan-only Markdown artifact | Done | This file | Markdown review | None |
| Update plan routing index | Done | `plans/README.md` routes transcript message top-gap work here | Markdown review | None |
| Run max-confidence review | Done | Four read-only investigate lanes reviewed UX, XAML feasibility, validation, and workflow/scope | Synthesized in this plan | None |
| Implement spacing fix | Pending | Not implemented by request | Future implementation validation | User requested no implementation in this task |
| Validate product behavior | Pending | Not run; product code was not changed | Future implementation validation | No implementation in this task |

## Manual Blocker And Bypass Ledger

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| Final screenshot acceptance | Visual density is subjective and screenshot-specific | User/operator visual confirmation after implementation | Headless tests can measure geometry but cannot decide final subjective feel | Use automated geometry first, then request/accept manual Windows screenshot smoke if needed | Not yet requested | Open for future implementation | Implement focused fix, validate, then ask for visual confirmation only if automated proof does not settle it |

## Validation Result For This Plan-Only Task

- Product build/tests: not applicable; no product code, tests, runtime behavior, public contracts, or sidecar expectations changed.
- Docs-only validation: passed. `git diff --check` produced no output, and `rg "^(<<<<<<<|=======|>>>>>>>)" plans/2026-05-20-transcript-message-top-gap-plan.md plans/README.md` produced no output.
