# Transcript Selectable Text Investigation

Date: 2026-05-29

Status: Investigation record plus conservative implementation addendum. The conservative implementation has been applied in this task branch/worktree, and the final validation lane has verdict `validated`; this record does not claim coordinator completion, local handoff, push, merge, or cleanup.

## User Request And Non-Goals

Requested outcome: investigate how to make transcript text selectable while preserving the existing transcript layout, theming, copy affordances, and scroll stabilization behavior.

Original non-goals for the committed investigation record, superseded only by the conservative implementation addendum below:

- Do not implement selectable text.
- Do not change AXAML, C#, styles, tests, product contracts, or runtime behavior.
- Do not change transcript layout, spacing, padding, typography, theming, copy buttons, or scroll behavior.
- Do not require cross-message or cross-element selection; selecting text within individual bubbles, sub-bubbles, or text elements is enough.
- Do not redesign existing whole-message, whole-response, code-block, reasoning, or tool-field copy buttons.

Implementation update approved by the user on 2026-05-29:

- Ideally all readable transcript text should become selectable eventually, but this pass is conservative and converts only safe leaf text.
- Chrome outside the transcript remains non-selectable.
- Transcript-local labels may be selectable only when non-interactive and safe; button/icon/control chrome and conflicted expander/toggle labels stay non-selectable.
- Losing selection after any future virtualization or recycling is accepted.
- Default platform selection theming is accepted initially; no custom selection styling should be added unless needed to preserve readability or compile.

Accepted constraints from the request:

- Layout is the highest-priority risk.
- Scrolling is the second-highest-priority risk.
- Prior scroll stabilization must not regress.
- Virtualization is a risk and possible future requirement, but current transcript rendering is intentionally non-virtualizing.
- Selection may be lost if a later virtualized offscreen bubble is recycled.

## Done Ledger

| Item | Status | Evidence |
| --- | --- | --- |
| Read repo operating instructions | Done | `AGENTS.md` read before write work; `worktree-flow` loaded. |
| Created exclusive WSL task worktree | Done | Worktree: `/home/operator/source/repos/worktrees/OpenCodeAvalonia-transcript-selectable-text-investigation`; branch: `ai/transcript-selectable-text-investigation`; base: fetched `origin/dev`. |
| Inspected docs maintenance and plan routing rules | Done | `docs/playbooks/docs-maintenance.md` and `plans/README.md` reviewed. |
| Inspected relevant transcript rendering and scroll references | Done | `OpenCodeControl.axaml`, `OpenCodeControl.axaml.cs`, `OpenCodeControl.Transcript.cs`, `docs/reference/control-contract.md`, and transcript test references inspected for names and risks. |
| Synthesized xhigh investigation lanes | Done | Lane A, B, and C session IDs and findings recorded below. |
| Added durable investigation record | Done | This file. |
| User approved conservative implementation pass | Done | Current addendum records the 2026-05-29 user decisions above. |
| Implement selectable transcript leaf text | Done | `OpenCodeControl.axaml` uses `SelectableTextBlock` only for safe transcript body/detail/code leaves listed in the implementation addendum. |
| Preserve transcript scroll architecture | Done | `ScrollViewer#TranscriptScrollViewer`, `ItemsRepeater#TranscriptItems`, and `NonVirtualizingStackLayout` were not changed. |
| Preserve copy controls and toggle routing | Done | Existing copy buttons, open buttons, detail toggle event handlers, and scroll handlers were not changed. |
| Preserve text styles for converted leaves | Done | `OpenCodeControl.Styles.axaml` changed `TextBlock.ocaChrome...` selectors to `:is(TextBlock).ocaChrome...` so `SelectableTextBlock` keeps the same font and line-height resources. |
| Add focused structural regression coverage | Done | `TranscriptBodyAndCodeLeavesUseSelectableTextWithoutSelectingToggleChrome` verifies safe markdown/code/tool body leaves are selectable and tool toggle/field-label chrome is not. |

## Manual Blocker And Bypass Ledger

| Blocker or bypass | Status | Current handling |
| --- | --- | --- |
| Manual UI selection smoke | Not run | Manual/operator-owned; no GUI/sample app was launched in this implementation pass. |
| Product build/test validation | Partially run | Targeted controls tests and transcript risk groups passed. Fast solution suite failed once on an unrelated Zellij SampleHost cross-thread access exception outside the changed controls transcript files; the exact failed test passed on rerun, as recorded below. |
| Avalonia `SelectableTextBlock` compile proof in this repo | Passed | Targeted `dotnet test` built `OpenCodeAvalonia.Controls` and `OpenCodeAvalonia.Controls.Tests` successfully with `SelectableTextBlock` in AXAML. |
| Virtualized transcript selection persistence | Accepted limitation | Current transcript host is non-virtualizing. If virtualization is later introduced, selection in recycled offscreen visuals may be lost unless separately designed. |
| Cross-message selection | Explicitly out of scope | Individual text-element selection is enough for the requested product behavior. |

## Xhigh Investigation Lanes

Lane A, session `session-id-0701`:

- Verdict: targeted `SelectableTextBlock` replacement is the lowest-risk path.
- Rationale: `SelectableTextBlock` inherits `TextBlock`, supports wrapping, text selection, and copy, and avoids read-only `TextBox` template and visual differences.
- Main transcript text leaves are plain `TextBlock` instances in `src/OpenCodeAvalonia.Controls/OpenCodeControl.axaml`, especially markdown paragraphs/headings/quotes/list items around lines 324-329, reasoning/body text around 416 and 423, and tool input/output/error text around 486, 495, and 504.
- Existing copy buttons are separate around lines 290, 336, 414, 483, 492, 501, and 557 and should remain unchanged.
- `TranscriptScrollViewer` is around lines 172-180; scroll handlers and stabilization live in `OpenCodeControl.axaml.cs` and `OpenCodeControl.Transcript.cs`.
- Layout/theming tests protect padding, line height, radius, and wrapping; scroll tests protect bottom follow and off-bottom anchors.
- `ItemsRepeater` uses `NonVirtualizingStackLayout` around lines 617-624.
- Style selectors may need `:is(TextBlock)` or explicit `SelectableTextBlock` selectors if implementation changes styled text element types.

Lane B, session `session-id-0700`:

- Verdict: current transcript scrolling is explicit `ScrollViewer` plus non-virtualizing `ItemsRepeater`; there is no current item virtualization.
- `docs/reference/control-contract.md` records `ScrollViewer#TranscriptScrollViewer`, non-selecting `ItemsRepeater#TranscriptItems`, `NonVirtualizingStackLayout`, and no `ListBoxItem` wrappers because a prior virtualized direction caused disruptive extent jumps.
- Scroll state fields live in `OpenCodeControl.axaml.cs` around lines 216-237; handlers live around lines 319-328.
- Stabilization logic in `OpenCodeControl.Transcript.cs` covers message changes, layout/size changes, wheel/keyboard/scrollbar user input, programmatic corrections, anchor capture/restore, and detail expander pause/restore semantics.
- The view model reuses stable message items in `OpenCodeControlViewModel.cs` around lines 1330-1408, and render caches are bounded in `OpenCodeControlViewModel.Rendering.cs`.
- Test coverage includes `OpenCodeControlTests.TranscriptRendering.cs` no-selectable-chrome/ListBox-wrapper assertions around lines 1133-1171 and many `Risk=TranscriptScroll` cases in `OpenCodeControlTests.TranscriptScroll.cs` around lines 159-1126.
- Key risks: pointer/focus/routing changes, wheel over selectable children, touch panning versus selection, keyboard focus, and line metric changes.
- Existing tests do not directly simulate text selection drag or wheel over selectable text children.

Lane C, session `session-id-0699`:

- Verdict: Avalonia `12.0.1` is used by `src/OpenCodeAvalonia.Controls/OpenCodeAvalonia.Controls.csproj`; `SelectableTextBlock` appears available by docs/API knowledge, but exact repo build should confirm in implementation mode.
- Recommended option: replace only user-visible transcript text leaves with `SelectableTextBlock`.
- Suggested replacement targets: markdown paragraphs, headings, quotes, list items, code token text, generated-context detail text, reasoning detail text, original-prompt text, tool title/status/details where useful, tool input/output/error fields, compaction recall notices/errors, and child/detail description text where operator selection has value.
- Suggested non-targets unless explicitly useful: status chips, labels, timestamps, glyphs, icons, buttons, metadata headers, copy button content, and small structural chrome.
- Rejected alternatives: read-only borderless `TextBox`, custom overlay selection, WebView/rich-text rewrite, and cross-message selection architecture.

## Current Rendering Architecture

- `OpenCodeControl.axaml` owns the transcript visual tree inside `ScrollViewer#TranscriptScrollViewer`.
- A `DataTemplate` resource named `TranscriptMessageTemplate` renders normalized `OpenCodeMessageViewItem` groups.
- Message groups project ordered child blocks rather than flattening all content into one document.
- Main textual leaves are mostly `TextBlock` controls inside bubbles, detail bubbles, markdown blocks, code token rows, and tool field sections.
- Existing copy actions are separate `Button` controls and should remain intact because they copy whole messages, whole code blocks, reasoning, generated context, or tool fields.
- The current renderer is block-oriented and simplified by design: no embedded browser/document surface, no raw HTML rendering, and no full rich-text document selection surface.
- `OpenCodeAvalonia.Controls.csproj` references Avalonia `12.0.1` and `Avalonia.Controls.ItemsRepeater` `12.0.0`.

## Current Scrolling And Virtualization Architecture

- The top-level transcript host is an explicit `ScrollViewer#TranscriptScrollViewer` with horizontal scrolling disabled and vertical scrolling auto-enabled.
- The scroll content contains `Border#TranscriptScrollContentPaddingHost` and `ItemsRepeater#TranscriptItems`.
- `TranscriptItems` uses `NonVirtualizingStackLayout`, so there is no current top-level item virtualization.
- `docs/reference/control-contract.md` requires the host to avoid `ListBoxItem` wrappers, selector row chrome, hover row wash, and selected row state.
- Scroll stabilization tracks bottom lock, programmatic scroll, queued follow passes, geometry, user scroll input, viewport anchors, and detail-expansion anchor state.
- User wheel, keyboard navigation, and scrollbar/thumb gestures suspend bottom-follow behavior when they represent explicit operator intent.
- Stable message item reuse and bounded render caches reduce unnecessary transcript churn, which helps protect scroll anchors and reduces selection churn in the current non-virtualized model.

## Option Matrix

| Option | Layout risk | Scrolling risk | Selection behavior | Verdict |
| --- | --- | --- | --- | --- |
| Replace targeted text leaves with `SelectableTextBlock` | Low if metrics and styles are preserved | Low to medium; pointer/focus behavior must be tested | Per-element text selection and copy | Recommended. |
| Replace bubbles or detail bodies with read-only borderless `TextBox` | Medium to high because templates, padding, caret, focus, and line metrics differ | Medium; focus and wheel routing likely differ | Per-field selection | Reject. Too much visual/template risk. |
| Add custom selection overlay over existing `TextBlock` elements | High complexity | Medium to high; hit testing and scroll drag interactions become custom | Could support richer ranges | Reject. Not justified for per-element selection. |
| Embed WebView/rich text/document surface | Very high | High; nested scrolling and theming diverge | Rich selection | Reject. Violates control-first transcript architecture. |
| Implement cross-message transcript document selection | High | High | Broad range selection | Out of scope. |
| Leave text non-selectable and rely only on copy buttons | None | None | Existing whole-copy only | Does not satisfy requested selectable text behavior. |

## Recommended Path

Use a narrow `SelectableTextBlock` conversion for user-visible transcript text leaves only.

Investigation implementation principles, later narrowed and applied by the conservative implementation addendum:

- Replace one class of text leaf at a time, preserving all existing property values, resource bindings, margins, font sizes, wrapping, foregrounds, and visibility bindings.
- Keep every existing copy button unchanged.
- Avoid replacing structural labels, glyphs, button contents, diagnostics metadata, and short chrome unless there is a concrete selection need.
- Confirm `SelectableTextBlock` availability in the repo by compiling the controls project after the first narrow replacement.
- Prefer no new styles. If current `TextBlock`-targeted styles stop applying, update selectors narrowly with `:is(TextBlock)` or duplicate scoped selectors for `SelectableTextBlock` without changing resource values.
- Do not change the transcript host, repeater layout, scroll viewer, item template structure, alignment containers, borders, or spacing resources.

## Conservative Implementation Addendum

Implementation date: 2026-05-29.

Converted safe transcript leaves in `src/OpenCodeAvalonia.Controls/OpenCodeControl.axaml`:

- Generated-context expanded body and preview text.
- Protocol notices.
- Markdown paragraph, heading, quote, list-item, and code-token text.
- Prompt error/interrupted body notice text, while preserving their short status labels as chrome.
- Expanded reasoning body text, while preserving reasoning toggle/header labels as chrome.
- Synthetic original-prompt body text.
- Tool detail values: title, call id, status, patch phase/scope/file path/change count, input, output, error, and generic detail values.
- Compaction marker display text and compaction recall notice/empty/error body text.
- Child-session title/description text and file-part display name text, while preserving their `Open` buttons.

Intentionally left non-selectable in this pass:

- All text inside detail toggle buttons: Working, compaction summary, generated context, reasoning, and tool toggle glyphs/labels. These surfaces have click, pointer, and keyboard handlers, so selectable text could conflict with expansion routing.
- Copy/open/retry button content and icon/path chrome.
- Queued follow-up status, inline thinking indicator, completed-turn footer, command/composer/header chrome, and other non-transcript chrome.
- Tool field labels such as `Input`, `Output`, `Error`, `Status`, `Title`, `Call id`, `Patch progress`, `Phase`, and `Scope` because they are structural chrome rather than body/detail text.
- Code block language labels because they are code-block chrome adjacent to the copy button; only code tokens were converted.
- Diagnostics rail popup labels/values because the rail/popup is hover/focus-controlled diagnostic chrome, not stable transcript body text.
- Loading compacted range text because it is transient status chrome; recall notice/empty/error bodies were converted.

Style selector changes:

- Existing `TextBlock.ocaChrome`, `.markdownText`, `.markdownHeading`, `.codeBlockLabel`, and `.codeBlockToken` selectors were broadened to `:is(TextBlock)...`.
- No resource values, brushes, font sizes, line heights, margins, padding, or selection brushes were changed.
- Default `SelectableTextBlock` selection theming is used.

Test changes:

- Added `TranscriptBodyAndCodeLeavesUseSelectableTextWithoutSelectingToggleChrome` in `tests/OpenCodeAvalonia.Controls.Tests/OpenCodeControlTests.TranscriptRendering.cs`.
- Added shared test helpers for visible selectable and non-selectable text assertions.
- The new test proves representative markdown body/code leaves and expanded tool body values render as `SelectableTextBlock`, while tool toggle text and `Input`/`Output` labels remain non-selectable `TextBlock`s.

## Layout And Theming Risk Controls

- Preserve every existing layout-affecting property on replaced text leaves: `FontSize`, `FontFamily`, `FontWeight`, `FontStyle`, `Foreground`, `TextWrapping`, `TextTrimming`, `Margin`, `HorizontalAlignment`, `VerticalAlignment`, and resource bindings.
- Do not introduce `TextBox`, caret chrome, selection borders, extra padding, template controls, or focus rings that change transcript geometry.
- Keep code-block horizontal scroll structure unchanged. If code token text becomes selectable, verify token-row width and horizontal scrollbar behavior because code lines are composed from many token elements.
- Keep markdown block spacing and line metrics unchanged. Existing tests around verticality, wrapping, and transcript geometry should remain meaningful.
- Keep copy buttons, open buttons, toggles, and action panels outside the replacement scope so their layout and automation behavior remain stable.
- If style selectors are changed, only broaden selectors enough to maintain existing `TextBlock` styling on `SelectableTextBlock`; do not alter resource values.

## Scrolling And Virtualization Risk Controls

- Do not change `ScrollViewer#TranscriptScrollViewer`, `ItemsRepeater#TranscriptItems`, or `NonVirtualizingStackLayout` in the selectable-text implementation slice.
- Treat pointer, wheel, keyboard, and focus routing as the primary scroll risk area.
- Verify wheel input over selectable text still reaches the transcript scroll viewer or otherwise preserves the user-scroll intent model.
- Verify click-drag selection does not falsely trigger scrollbar-specific logic or disturb bottom-follow state beyond expected user input.
- Verify keyboard focus inside selectable text does not break transcript key handling expectations for scrolling and bottom-follow unlock/relock behavior.
- Keep selection persistence expectations modest: current non-virtualized visuals should not be recycled, but a future virtualized transcript may lose selection for offscreen recycled bubbles.
- Do not enable virtualized `ItemsRepeater` layout in the same implementation slice. If virtualization is later reintroduced, it needs its own scroll extent, anchor, selection persistence, and recycled-control risk plan.

## Investigation Implementation Sketch

This sketch is preserved as investigation guidance. The conservative implementation addendum above records the narrowed slice that has now been applied in this task branch/worktree.

1. Start from a fresh task worktree and re-read `AGENTS.md`, `docs/playbooks/docs-maintenance.md`, `docs/reference/control-contract.md`, and this investigation.
2. Confirm `SelectableTextBlock` namespace availability in Avalonia 12.0.1 through a minimal compile after the first replacement.
3. Convert the safest visible leaves first: markdown paragraph, heading, quote, and list item text in `OpenCodeControl.axaml` around lines 324-329.
4. Run targeted rendering tests before expanding the replacement set.
5. Convert reasoning and original-prompt text around lines 416 and 423 if the first pass preserves layout.
6. Convert tool input/output/error text around lines 486, 495, and 504, preserving monospace and wrapping properties.
7. Consider code-block token text separately because tokenized lines have horizontal layout and localized horizontal scrolling.
8. Keep all copy buttons unchanged and verify the copy-button tests still exercise the same commands.
9. Add or adjust tests only for observable behavior and regression controls; do not add product-only shims or fake APIs.
10. Leave cross-message selection and virtualized selection persistence out of scope unless the user explicitly promotes them.

## Validation Plan

Docs-only validation for this investigation record:

- Run `git diff --check` from the task worktree.
- Search edited Markdown for unresolved conflict markers.
- Review `git status --short`, `git diff --name-only`, and `git diff --stat`.
- Product build/tests are not applicable because this lane changes only one Markdown investigation record.

Investigation validation guidance for implementation lanes:

- Build or otherwise compile the controls project to confirm `SelectableTextBlock` availability and AXAML parsing.
- Run targeted transcript rendering tests that cover no selector chrome/ListBox wrappers, markdown layout, code-block layout, copy controls, and representative text leaves.
- Run targeted new tests if added for selectable text presence without layout/theming drift.
- Run `dotnet test OpenCodeAvalonia.sln --filter "Risk=TranscriptRendering"`.
- Run `dotnet test OpenCodeAvalonia.sln --filter "Risk=TranscriptScroll"`.
- Run `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` as appropriate for a code-changing lane.
- Treat UI/manual text-selection smoke as manual/operator-owned unless the user explicitly delegates that exact UI launch.

Implementation validation expectations for this pass:

- Run targeted controls tests that compile AXAML and cover selectable leaf structure.
- Run `git diff --check` before handoff.
- Do not launch GUI/sample apps.
- Broader `Risk=TranscriptRendering` and `Risk=TranscriptScroll` suites were run and passed. `Speed!=Slow` was run and had one unrelated Zellij SampleHost cross-thread access exception outside the changed controls transcript files; exact rerun passed.

## Remaining Risks And Open Questions

- Exact `SelectableTextBlock` AXAML namespace and compile behavior has targeted implementation-mode proof through the controls test build; the fast solution suite had one unrelated Zellij SampleHost failure, and the exact failed test passed on rerun.
- Selection drag and wheel-over-selectable-child behavior are not directly covered by current tests.
- Touch panning versus text selection may need manual or targeted UI-level validation if touch is in scope.
- Code-block token text selection could be awkward because each token is a separate text element; whole-line selection may not work without a larger code rendering change, which is not recommended in the first slice.
- Keyboard focus behavior inside selectable text may alter how Up/Down/Page/Home/End reach transcript scroll handling.
- Future virtualization could recycle selected text visuals and lose selection; current non-virtualized host avoids that risk for now.

## Investigation Final Recommendation

This final recommendation is preserved as the investigation conclusion; the conservative implementation addendum records the applied subset for this pass.

The later implementation should narrowly replace user-visible transcript `TextBlock` leaves with Avalonia `SelectableTextBlock`, preserving every existing layout and theme property and keeping the current `ScrollViewer` plus non-virtualizing `ItemsRepeater` architecture unchanged. Do not use read-only `TextBox`, custom selection overlays, WebView/rich document surfaces, cross-message selection, or virtualization changes in the same slice.

## Validation Record

Initial docs-only investigation validation before the implementation pass:

- `git diff --check`: passed for tracked diff at that time; tracked diff was empty because that lane added one untracked Markdown file and did not stage or commit it.
- `git diff --no-index --check /dev/null plans/2026-05-29-transcript-selectable-text-investigation.md`: passed; no whitespace errors reported for the new Markdown file.
- Conflict-marker scan for `plans/2026-05-29-transcript-selectable-text-investigation.md`: passed; no unresolved conflict markers reported.
- `git status --short`: passed for scope review at that time; only `plans/2026-05-29-transcript-selectable-text-investigation.md` was changed in that docs-only lane.
- Product build/test suites: not applicable for that docs-only investigation lane and explicitly out of scope for that turn.

Implementation pass validation on 2026-05-29:

- `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~TranscriptBodyAndCodeLeavesUseSelectableTextWithoutSelectingToggleChrome|FullyQualifiedName~CodeBlockTextUsesExplicitNonClippingLineMetrics|FullyQualifiedName~OneLineTranscriptTextBubbleUsesComposerDensityGeometry"`: passed; 3 passed, 0 failed, 0 skipped.
- `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "Risk=TranscriptRendering"`: passed; 10 passed, 0 failed, 0 skipped.
- `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "Risk=TranscriptScroll"`: passed; 15 passed, 0 failed, 0 skipped.
- `git diff --check`: passed; no whitespace errors reported.
- Conflict-marker scan across `*.cs`, `*.axaml`, and `*.md`: passed; no unresolved conflict markers reported.
- Final `git status --short` scope review: five modified files in the plan, controls AXAML/styles, and controls tests; no staged files.
- GUI/sample app launch: not run, per user constraint.
- Full unfiltered solution test suite: not run.

Final validation lane evidence on 2026-05-29:

- Verdict: validated.
- `git rev-parse --show-toplevel`: passed; output `/home/operator/source/repos/worktrees/OpenCodeAvalonia-transcript-selectable-text-investigation`.
- `git branch --show-current`: passed; output `ai/transcript-selectable-text-investigation`.
- `git status --short --untracked-files=all`: passed; exactly five expected modified tracked files and no untracked files: `plans/2026-05-29-transcript-selectable-text-investigation.md`, `src/OpenCodeAvalonia.Controls/OpenCodeControl.Styles.axaml`, `src/OpenCodeAvalonia.Controls/OpenCodeControl.axaml`, `tests/OpenCodeAvalonia.Controls.Tests/OpenCodeControlTests.Shared.cs`, and `tests/OpenCodeAvalonia.Controls.Tests/OpenCodeControlTests.TranscriptRendering.cs`.
- `git diff --name-status`: passed; expected five files only.
- `git diff --name-only --diff-filter=U`: passed; no unresolved conflicts.
- `git diff --check`: passed; no whitespace errors reported.
- Conflict-marker scan over changed files: passed; no unresolved conflict markers reported.
- `dotnet test OpenCodeAvalonia.sln --filter "TranscriptBodyAndCodeLeavesUseSelectableTextWithoutSelectingToggleChrome"`: passed; 1 controls test passed.
- `dotnet test OpenCodeAvalonia.sln --filter "Risk=TranscriptRendering"`: passed; 10 controls tests passed.
- `dotnet test OpenCodeAvalonia.sln --filter "Risk=TranscriptScroll"`: passed; 15 controls tests passed.
- `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"`: failed once due to `OpenCodeAvalonia.ZellijSampleHost.Tests.ZellijSampleHostTests.ExactSessionRestoreUsesSessionRunTargetAndFreshPanesIgnoreIt` with an Avalonia Headless cross-thread access exception outside the changed controls transcript files.
- `dotnet test OpenCodeAvalonia.sln --filter "ExactSessionRestoreUsesSessionRunTargetAndFreshPanesIgnoreIt"`: passed on exact rerun; 1 Zellij SampleHost test passed.
- GUI/sample app launch: not run.
- Full unfiltered solution suite: not run.
