# Message Bubble Density Plan

## Scope

- Plan a focused visual-density pass for reusable `OpenCodeControl` transcript message bubbles.
- Reduce the corner radius and interior padding of all border-backed transcript message bubbles so they feel as tight as the prompt input shown by the user.
- Preserve transcript behavior, message projection, copy/open affordances, public control contracts, runtime behavior, and host/sample shell boundaries.
- Do not implement this pass in this plan-only task.

## User Target

- The prompt input is the visual reference: tight text-to-border spacing and a small radius.
- Current composer resources already use a small prompt radius and tight text padding: `OpenCodeControlComposerPromptCornerRadius` is `4`, and `OpenCodeControlComposerTextBoxPadding` is `3,0,3,2`.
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
   - Reduce `OpenCodeControlTranscriptTextPadding` from `8` to a prompt-like compact value, likely `3,1,3,2` or `4,2` after headless/manual visual check.
   - Reduce `OpenCodeControlTranscriptDetailBubblePadding` from `7` to the same compact family, likely `4,2`.
   - Reduce nested markdown/code/inline-thinking padding resources proportionally while preserving code legibility and scrollbar hit area.
3. Replace inline transcript bubble radii in `OpenCodeControl.axaml` with the new resources and reduce the numeric values:
   - Main message bubbles: `TranscriptTextBlock`, `OriginalPromptBlock`, `ChildSessionBlock`, and `FilePartBlock`.
   - Expanded/detail bubbles: `GeneratedContextDetailBubble`, `ReasoningDetailBubble`, `ToolDetailBubble`, and nested patch/input/output/error detail borders.
   - Markdown/content bubbles: quote, code block, and inline thinking indicator if they visually read as message bubbles in the transcript.
4. Leave non-bubble layout alone unless validation shows clipping:
   - Do not change transcript group margins, rail column widths, side-action spacing, inter-message spacing, or composer layout in this pass.
   - Do not change status chips, toolbar buttons, command palette cards, error card, or sample-host pane chrome.
5. Add or adjust focused control tests only where useful:
   - Prefer resource/style assertions for new transcript bubble radius resources and compact padding values.
   - Add a headless rendering/layout check only if existing tests already expose these named borders reliably.
6. Validate with focused control tests, then the fast solution suite if product XAML/resources changed.

## Expected Files For The Future Implementation

- `src/OpenCodeAvalonia.Controls/OpenCodeControl.Resources.axaml`
- `src/OpenCodeAvalonia.Controls/OpenCodeControl.axaml`
- Likely `tests/OpenCodeAvalonia.Controls.Tests/OpenCodeControlTests.TranscriptRendering.cs` or `tests/OpenCodeAvalonia.Controls.Tests/OpenCodeControlTests.BaselineLayout.cs` for focused style/resource coverage.
- No runtime, Core contract, DebugHost, or Zellij SampleHost changes are expected.

## Validation Plan For The Future Implementation

- passed target: focused controls test covering transcript bubble style resources or named-border values.
- passed target: `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` after XAML/resource edits.
- passed target: `git diff --check`.
- not applicable: runtime sidecar/live provider validation, because this is a visual control resource/layout-only change.
- manual recommended: screenshot compare against the user-provided prompt input tightness when a Windows/UI smoke route is available.

## Done Ledger

- [x] Read current repo instructions and loaded `worktree-flow` before write work.
- [x] Created exclusive task worktree `/home/operator/source/repos/worktrees/OpenCodeAvalonia-message-bubble-density-plan` on branch `ai/message-bubble-density-plan` from fetched `origin/dev`.
- [x] Loaded Avalonia guidance for UI planning boundaries.
- [x] Inspected current transcript bubble XAML/resources and existing control-test locations.
- [x] Wrote this plan without changing product UI code.
- [ ] Implementation is intentionally not started per user instruction.
- [ ] Visual/manual screenshot acceptance is intentionally deferred until implementation is authorized.

## Manual Blocker And Bypass Ledger

- User instruction blocks implementation in this task: create the Markdown plan only.
- Manual screenshot validation is not available for this plan-only task and is deferred to the implementation pass.
- No credential, sidecar, provider, or external mutation blocker is expected for the future UI-density implementation.
