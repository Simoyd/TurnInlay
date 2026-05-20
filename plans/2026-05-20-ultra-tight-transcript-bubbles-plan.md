# Ultra-Tight Transcript Bubbles Plan

## Status

- Phase: max-confidence reviewed and ready for implementation authorization; implementation is intentionally not started.
- Last updated: 2026-05-20.
- Current confidence: high that the remaining visual bulk is caused by transcript text line-height plus still-positive vertical padding; one coupled side-action sizing risk is identified for implementation.
- Next action: wait for explicit implementation authorization, then make the focused control-resource/XAML/test changes below.

## User Target

- The user-provided prompt-input reference shows a very tight chip-like border around text: approximately prompt-composer density, with minimal vertical inset and small horizontal inset.
- The current transcript user bubble screenshot still shows too much interior space around short text such as `test` and `use some tools`.
- The requested next step for this turn is to investigate and create this Markdown plan in the repo only; do not implement UI changes yet.

## Investigation Findings

- Current landed transcript bubble resources are already reduced from the original large values, but they are still not as tight as the prompt-input reference:
  - `OpenCodeControlTranscriptTextPadding` is `4,2`.
  - `OpenCodeControlTranscriptDetailBubblePadding` is `4,2`.
  - `OpenCodeControlTranscriptBubbleCornerRadius`, `OpenCodeControlTranscriptDetailBubbleCornerRadius`, and `OpenCodeControlTranscriptNestedContentCornerRadius` are all `4`.
- Plain short text in `TranscriptTextBlock` is rendered through a paragraph `TextBlock` with `Classes="markdownText"`, `FontSize="15"`, and `LineHeight="{DynamicResource OpenCodeControlMarkdownTextLineHeight}"`.
- `OpenCodeControlMarkdownTextLineHeight` is currently `22`, while the prompt composer text uses `OpenCodeControlComposerTextBoxLineHeight` of `20` plus `OpenCodeControlComposerTextBoxPadding` of `3,0,3,2` and a top trim.
- The visible height of a one-line transcript bubble is therefore still roughly: `22` line height + `2 + 2` vertical padding + `1 + 1` border = about `28px`, before renderer/font nuances. That matches the user's "still too much" screenshot more than the prompt-input target.
- The earlier density pass changed border padding/radius, but did not reduce the paragraph line-height that dominates perceived vertical bulk for one-line transcript bubbles.
- The current focused density test only asserts resource values and representative named-border assignment. It does not fail when a one-line bubble remains visually too tall compared with the prompt composer target.
- Current `Button.messageIconAction` min size is `30x30`; an ultra-tight one-line bubble near `24px` height can no longer bottom-align with a taller side action unless the implementation also tightens the side action or changes the alignment expectation.

## Max-Confidence Review Synthesis

- Review lanes used: 4 read-only `investigate`/xhigh lanes.
- Lane scopes and task IDs:
  - Product/user visual outcome and scope boundary: `session-id-0934`.
  - Avalonia implementation feasibility and hidden coupling: `session-id-0933`.
  - Validation strategy and proof quality: `session-id-0932`.
  - Repo workflow and handoff durability: `session-id-0931`.
- Human-needed decisions now: none. The safe default is to implement the prompt-composer density target for plain transcript text bubbles, then use screenshot/manual acceptance after implementation for subjective final approval.
- True blockers: none for a future implementation pass.
- Material defaults decided from review:
  - Keep implementation in reusable `OpenCodeControl` and Controls tests only.
  - Prefer changing the existing `OpenCodeControlMarkdownTextLineHeight` from `22` to `20`, because current `markdownText` usage is transcript-local; add a new transcript-specific line-height resource only if implementation discovers a real non-transcript use.
  - Start with `OpenCodeControlTranscriptTextPadding` = `3,0,3,2` to match the composer text-box padding.
  - Do not tighten detail/tool/code/heading padding in the first pass unless implementation evidence shows those surfaces are part of the visible defect.
  - Keep transcript bubble corner radius at `4` unless a later visual review specifically calls out radius.
  - Treat `ChildSessionBlock` and `FilePartBlock` as inheriting tighter outer padding, but do not promise prompt-chip height because their `Open` buttons can dominate height.
  - Allow a narrow `Button.messageIconAction` density adjustment only if required to preserve existing side-action alignment/non-overlap after the bubble becomes shorter.
  - Add resource-derived geometry tests for one-line bubble height, not only hardcoded resource assertions.
  - Include transcript scroll risk validation because bubble height affects transcript extent, bottom-follow, and anchor behavior.

## Scope For The Future Implementation

- Scope is reusable `OpenCodeControl` transcript rendering under `src/OpenCodeAvalonia.Controls` plus matching control tests.
- Primary target is short border-backed transcript message bubbles:
  - `TranscriptTextBlock`
  - `OriginalPromptBlock`
  - `ChildSessionBlock`
  - `FilePartBlock`
- Detail bubbles may be tightened only if they visually read as the same message-bubble family and automated tests stay stable:
  - generated context details
  - reasoning details
  - tool detail and nested patch/input/output/error details
- Keep non-bubble chrome out of scope:
  - diagnostics popup
  - protocol notice rows
  - compaction marker rows
  - rails
  - toolbar/status chips
  - composer cards
  - sample-host pane chrome
- Do not change runtime, Core contracts, DebugHost, Zellij SampleHost, sidecar behavior, or public control APIs.
- Copy/action buttons stay out of scope unless the tighter bubble height makes the existing message side-action alignment invalid; in that case, allow the smallest possible `messageIconAction` size/padding adjustment as a directly coupled affordance fix.

## Proposed Implementation When Authorized

1. Tighten the main transcript bubble resource to the prompt-input density:
   - Change `OpenCodeControlTranscriptTextPadding` from `4,2` to `3,0,3,2` as the first implementation default.
   - If the first screenshot after implementation still looks too tall, the fallback is `3,0,3,1`; do not go to negative padding.
2. Reduce the paragraph line-height used inside message bubbles:
   - Change `OpenCodeControlMarkdownTextLineHeight` from `22` to `20` if implementation confirms the current `markdownText` style remains transcript-local.
   - Add a dedicated transcript resource such as `OpenCodeControlTranscriptTextLineHeight` only if implementation finds a real non-transcript `markdownText` consumer or a clearer narrowly scoped binding point.
   - Keep heading/code line-height resources unchanged unless a visual/manual review specifically identifies them as too padded.
3. Decide detail-bubble padding separately from main text bubbles:
   - Change `OpenCodeControlTranscriptDetailBubblePadding` from `4,2` to `3,1` or `3,0,3,2` only if detail panels still look visibly overpadded after main bubble tightening.
   - Preserve code-block readability: do not force `OpenCodeControlCodeBlockContentPadding` down to prompt-chip density unless the user explicitly wants code blocks equally tight.
4. Keep existing `CornerRadius` values at `4` unless the user specifically calls out radius next. The screenshots indicate padding/height is the problem, and the current radius already matches the prompt input's small radius reasonably well.
5. Add a regression test that measures actual one-line bubble geometry, not just resource values:
   - Render a one-line user message such as `test` in a headless `OpenCodeControl`.
   - Locate the visible `TranscriptTextBlock` and its child text block.
   - Assert the transcript text padding resource is the new tight value.
   - Assert the transcript paragraph line-height is `20` or matches the composer text line-height resource.
   - Assert the one-line bubble height from actual rendered geometry is no more than the computed target: line-height + vertical padding + border thickness + a small tolerance.
   - Keep an absolute ceiling near `24.5px` as a sanity check if headless metrics are stable enough.
6. Reconcile message side-action geometry if needed:
   - First run the existing copy-action bottom-alignment tests unchanged.
   - If the one-line bubble target makes the existing `30x30` message action impossible to align, reduce only `Button.messageIconAction` min size/padding enough to preserve alignment and hit clarity.
   - Do not broaden this into toolbar, ghost button, or composer-action density work.
7. Update the existing `TranscriptBubbleDensityResourcesApplyToRepresentativeBorders` expectations to the new resource values and add named-border checks for any new transcript line-height resource if exposed through styles.
8. Run focused Controls tests first, then broader fast validation if implementation touches XAML/resources:
   - `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter TranscriptBubbleDensityResourcesApplyToRepresentativeBorders`
   - the new one-line tight-bubble geometry test
   - `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "Risk=TranscriptRendering"`
   - `dotnet test OpenCodeAvalonia.sln --filter "Risk=TranscriptScroll"`
   - `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"`
   - `git diff --check`
9. Complete manual screenshot acceptance against the user's prompt-input reference after implementation. Automated tests can prevent regression, but they cannot fully prove the subjective visual target.

## Expected Files For The Future Implementation

- `src/OpenCodeAvalonia.Controls/OpenCodeControl.Resources.axaml`
- `src/OpenCodeAvalonia.Controls/OpenCodeControl.Styles.axaml`
- `src/OpenCodeAvalonia.Controls/OpenCodeControl.axaml` if a new transcript-specific line-height class/resource is needed in the template
- `tests/OpenCodeAvalonia.Controls.Tests/OpenCodeControlTests.TranscriptRendering.cs`
- Possibly `tests/OpenCodeAvalonia.Controls.Tests/OpenCodeControlTests.BaselineLayout.cs` only if existing geometry expectations need narrow updates after the bubble height changes

## Validation For This Plan-Only Turn

- passed: `git diff --check`.
- passed: changed-file conflict-marker scan for `^(<<<<<<<|=======|>>>>>>>)` over this plan and `plans/README.md`.
- not applicable: product build/tests, because this turn intentionally creates a plan and does not implement product UI changes.
- not run: manual screenshot acceptance, because no UI change was made in this turn.

## Done Ledger

- [x] Read current repo instructions and loaded `worktree-flow` before write work.
- [x] Loaded Avalonia guidance for UI planning boundaries.
- [x] Created exclusive task worktree `/home/operator/source/repos/worktrees/OpenCodeAvalonia-tighter-bubble-padding-plan` on branch `ai/tighter-bubble-padding-plan` from fetched `origin/dev`.
- [x] Inspected current transcript bubble resources, XAML usage, text styles, prompt-composer resources, and existing density tests.
- [x] Identified remaining bulk source: `OpenCodeControlMarkdownTextLineHeight` remains `22` for paragraph text inside bubbles while the prompt composer uses line-height `20`.
- [x] Wrote this plan without changing product UI code.
- [x] Ran docs-only validation.
- [x] Prepared the plan-only handoff for local task-branch commit.
- [x] Ran 4 read-only max-confidence review lanes.
- [x] Synthesized max-confidence findings into this plan.

## Manual Blocker And Bypass Ledger

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| Implementation withheld | User wants a future UI fix but said not to implement now | Explicit follow-up authorization to implement | Current prompt forbids implementation | Plan-only handoff with exact proposed changes | User explicitly requested plan-only | Clear for this turn | Wait for implementation authorization |
| Subjective visual tightness | Match prompt-input screenshot, not just numeric resources | Screenshot/manual acceptance after implementation | Automated headless tests cannot prove subjective visual match | Add geometry tests and still record manual screenshot acceptance separately | Not yet supplied | Deferred | Run UI screenshot route after implementation and record accept/reject |
| Exact final padding after first visual pass | Whether `3,0,3,2` or `3,0,3,1` best matches the screenshot | Visual comparison on rendered app | WSL plan-only turn cannot render/accept the final visual | Start with composer-matching `3,0,3,2`; fall back to `3,0,3,1` if still too tall | Not yet supplied | Deferred | Implement first candidate, screenshot, then adjust only if needed |
| Side-action coupling | Ultra-tight one-line bubbles may be shorter than existing copy action buttons | No user decision needed unless they reject touching action-button density | Exact geometry must be proven during implementation | Allow the smallest directly coupled `messageIconAction` size/padding adjustment only if existing alignment tests fail | Defaulted by max-confidence synthesis | Watch item | Preserve existing alignment/non-overlap tests; tighten side action only if required |
