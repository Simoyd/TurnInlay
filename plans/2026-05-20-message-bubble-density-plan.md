# Message Bubble Density Plan

## Status

- Phase: ready-for-implementation after max-confidence review.
- Last updated: 2026-05-20.
- Current confidence: high for scope, implementation shape, and validation route; final subjective visual acceptance still needs screenshot/manual comparison after implementation.
- Next action: wait for a separate explicit implementation prompt.

## Scope

- Plan a focused visual-density pass for reusable `OpenCodeControl` transcript message bubbles.
- Reduce the corner radius and interior padding of all border-backed transcript message bubbles so they feel as tight as the prompt input shown by the user.
- Preserve transcript behavior, message projection, copy/open affordances, public control contracts, runtime behavior, and host/sample shell boundaries.
- Do not implement this pass in this plan-only task.

## User Target

- The prompt input is the visual reference: tight text-to-border spacing and a small radius.
- Current composer resources already use a small prompt radius and tight text padding: `OpenCodeControlComposerPromptCornerRadius` is `4`, and `OpenCodeControlComposerTextBoxPadding` is `3,0,3,2`.
- The visible composer input surface uses `OpenCodeControlComposerSurfaceCornerRadius` (`6`) and `OpenCodeControlComposerSurfacePadding` (`2`), while the text presenter itself is tighter; the message-bubble default should favor the tighter prompt-text feel while avoiding `TextBlock` clipping.
- The message-bubble pass should move transcript bubbles toward that compact feel without creating clipped text, crowded icon actions, or unreadable code/detail content.

## Current Style Findings

- Main text and original-prompt bubbles use `OpenCodeControlTranscriptTextPadding` (`8`) and inline `CornerRadius="10"` in `src/OpenCodeAvalonia.Controls/OpenCodeControl.axaml`.
- Detail bubbles use `OpenCodeControlTranscriptDetailBubblePadding` (`7`) with inline radii of `8` or `7` for generated context, reasoning, tool, patch, input, output, and error detail panels.
- Child-session and file-part bubbles also use `OpenCodeControlTranscriptTextPadding` with `CornerRadius="10"`.
- Inline-thinking, quote, and code-block content use separate resources/radii: `OpenCodeControlInlineThinkingPadding` (`10,8`), `OpenCodeControlMarkdownQuotePadding` (`10,7`), `OpenCodeControlCodeBlockHeaderPadding` (`10,8`), `OpenCodeControlCodeBlockContentPadding` (`10`), and inline radii from `8` to `14`.
- Current message-bubble sizing is mostly inline in XAML plus resource-backed padding, so implementation should first centralize radius intent enough to keep future density edits coherent.

## Planned Implementation When Authorized

1. Add transcript-bubble radius resources near the existing transcript padding resources in `OpenCodeControl.Resources.axaml`:
   - `OpenCodeControlTranscriptBubbleCornerRadius` for main text/original prompt/child/file bubbles.
   - `OpenCodeControlTranscriptDetailBubbleCornerRadius` for generated context, reasoning, tool, and nested detail panels.
   - `OpenCodeControlTranscriptNestedContentCornerRadius` for quote/code/inline-thinking style content if the final visual sweep needs a separate value.
2. Tighten transcript padding resources toward the prompt-input density:
   - Default `OpenCodeControlTranscriptTextPadding` from `8` to `4,2`.
   - Default `OpenCodeControlTranscriptDetailBubblePadding` from `7` to `4,2`.
   - Reduce nested markdown/code/inline-thinking padding resources proportionally while preserving code legibility and scrollbar hit area; do not force code blocks all the way to prompt-tight values if readability degrades.
3. Replace inline transcript bubble radii in `OpenCodeControl.axaml` with the new resources and reduce the numeric values:
   - Main message bubbles: `TranscriptTextBlock`, `OriginalPromptBlock`, `ChildSessionBlock`, and `FilePartBlock`.
   - Expanded/detail bubbles: `GeneratedContextDetailBubble`, `ReasoningDetailBubble`, `ToolDetailBubble`, and nested patch/input/output/error detail borders.
   - Markdown/content bubbles: quote, code block, and inline thinking indicator if they visually read as message bubbles in the transcript.
   - Default main and detail transcript bubble radii to `4`; use a slightly larger nested code-block radius only if needed to preserve readable code-block containment.
4. Leave non-bubble layout alone unless validation shows clipping:
   - Do not change transcript group margins, rail column widths, side-action spacing, inter-message spacing, or composer layout in this pass.
   - Do not change status chips, toolbar buttons, command palette cards, error card, or sample-host pane chrome.
   - Do not change protocol-notice or compaction-marker transparent rows, diagnostics flyouts, rails, or action buttons.
5. Add or adjust focused control tests only where useful:
   - Assert new resource values and representative applied named-border values so the test proves inline radii were replaced.
   - Reuse existing named-border helpers and side-action geometry tests where possible; add brittle layout math only if regressions appear.
6. Validate with focused control tests, then the fast solution suite if product XAML/resources changed.

## Max-Confidence Review Synthesis

- Review lanes used: 4 read-only `investigate`/xhigh lanes.
- Lane scopes: product/user visual outcome, Avalonia implementation feasibility, validation/proof quality, and repo workflow/handoff durability.
- Human-needed decisions: none. The reviewers and parent resolved the plan to conservative local defaults.
- True blockers: none for later implementation. Direct merge/push closeout would need normal integration with current `origin/dev` first if requested later.
- Decided defaults:
  - Keep implementation in reusable `OpenCodeControl` only.
  - Use radius resources rather than more inline numeric radii.
  - Use `4,2` as the first implementation padding for main and detail text bubbles instead of `3,0,3,2`, because transcript `TextBlock` content does not have the composer `TextBox` presenter trim.
  - Use `4` as the first implementation radius for main/detail transcript bubbles, with code-block readability allowed to retain slightly more space if needed.
  - Treat inline-thinking, quote, and code-block surfaces as in scope only where they visually read as transcript message bubbles.
  - Exclude diagnostics popup, protocol notices, compaction marker rows, rails, action buttons, toolbar/status chips, composer cards, error card, and sample-host pane chrome.

## Expected Files For The Future Implementation

- `src/OpenCodeAvalonia.Controls/OpenCodeControl.Resources.axaml`
- `src/OpenCodeAvalonia.Controls/OpenCodeControl.axaml`
- Likely `tests/OpenCodeAvalonia.Controls.Tests/OpenCodeControlTests.TranscriptRendering.cs` or `tests/OpenCodeAvalonia.Controls.Tests/OpenCodeControlTests.BaselineLayout.cs` for focused style/resource coverage.
- No runtime, Core contract, DebugHost, or Zellij SampleHost changes are expected.

## Validation Plan For The Future Implementation

- passed target: focused controls test covering transcript bubble style resources and representative applied named-border values.
- passed target: `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` after XAML/resource edits.
- passed target: matching risk-targeted control/transcript tests, at minimum `Risk=TranscriptRendering`; add `Risk=TranscriptScroll` or exact transcript-scroll/reflow tests if padding changes affect scroll anchoring, detail expansion, or long transcript reflow.
- passed target: `git diff --check`.
- not applicable: runtime sidecar/live provider validation, because this is a visual control resource/layout-only change.
- manual recommended: screenshot compare against the user-provided prompt input tightness when a Windows/UI smoke route is available; if unavailable, report manual visual proof as `not run` or `blocked`, not as covered by headless tests.

## Done Ledger

- [x] Read current repo instructions and loaded `worktree-flow` before write work.
- [x] Created exclusive task worktree `/home/operator/source/repos/worktrees/OpenCodeAvalonia-message-bubble-density-plan` on branch `ai/message-bubble-density-plan` from fetched `origin/dev`.
- [x] Loaded Avalonia guidance for UI planning boundaries.
- [x] Inspected current transcript bubble XAML/resources and existing control-test locations.
- [x] Wrote this plan without changing product UI code.
- [x] Ran 4 read-only max-confidence review lanes and synthesized material findings into this plan.
- [ ] Implementation is intentionally not started per user instruction.
- [ ] Visual/manual screenshot acceptance is intentionally deferred until implementation is authorized.

## Manual Blocker And Bypass Ledger

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| Plan-only scope | Requested UI implementation | Separate implementation authorization | User explicitly said to make an MD plan and not implement | Plan artifact only; no product UI edits | Confirmed by user instruction | Clear for planning; implementation not started | Wait for separate implementation prompt |
| Visual screenshot acceptance | Subjective match to prompt-input tightness | Human/UI screenshot review after implementation | This WSL planning pass cannot provide manual visual acceptance and implementation is out of scope | Future implementation should run automated layout tests and report manual screenshot proof as passed/not run/blocked | Not yet requested for implementation | Deferred | Revisit during implementation validation |
