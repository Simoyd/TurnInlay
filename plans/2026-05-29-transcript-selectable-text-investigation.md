# Transcript Selectable Text Investigation

Date: 2026-05-29

Status: Investigation record only. No selectable-text implementation has been made in this lane.

## User Request And Non-Goals

Requested outcome: investigate how to make transcript text selectable while preserving the existing transcript layout, theming, copy affordances, and scroll stabilization behavior.

Non-goals for this lane:

- Do not implement selectable text.
- Do not change AXAML, C#, styles, tests, product contracts, or runtime behavior.
- Do not change transcript layout, spacing, padding, typography, theming, copy buttons, or scroll behavior.
- Do not require cross-message or cross-element selection; selecting text within individual bubbles, sub-bubbles, or text elements is enough.
- Do not redesign existing whole-message, whole-response, code-block, reasoning, or tool-field copy buttons.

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
| Implement selectable transcript text | Out of scope | This lane is docs/planning only. |

## Manual Blocker And Bypass Ledger

| Blocker or bypass | Status | Current handling |
| --- | --- | --- |
| Manual UI selection smoke | Not run | Manual/operator-owned unless a later implementation lane is explicitly delegated to launch UI. This investigation does not claim UI proof. |
| Product build/test validation | Not run | Out of scope for this docs-only investigation. Product tests become applicable in a later implementation lane. |
| Avalonia `SelectableTextBlock` compile proof in this repo | Not run | Later implementation should confirm by building targeted controls code after replacing elements. This record relies on docs/API knowledge plus package version inspection, not source proof. |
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

Recommended implementation principles for a later lane:

- Replace one class of text leaf at a time, preserving all existing property values, resource bindings, margins, font sizes, wrapping, foregrounds, and visibility bindings.
- Keep every existing copy button unchanged.
- Avoid replacing structural labels, glyphs, button contents, diagnostics metadata, and short chrome unless there is a concrete selection need.
- Confirm `SelectableTextBlock` availability in the repo by compiling the controls project after the first narrow replacement.
- Prefer no new styles. If current `TextBlock`-targeted styles stop applying, update selectors narrowly with `:is(TextBlock)` or duplicate scoped selectors for `SelectableTextBlock` without changing resource values.
- Do not change the transcript host, repeater layout, scroll viewer, item template structure, alignment containers, borders, or spacing resources.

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

## Later Implementation Sketch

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

Later implementation validation, if selectable text is implemented:

- Build or otherwise compile the controls project to confirm `SelectableTextBlock` availability and AXAML parsing.
- Run targeted transcript rendering tests that cover no selector chrome/ListBox wrappers, markdown layout, code-block layout, copy controls, and representative text leaves.
- Run targeted new tests if added for selectable text presence without layout/theming drift.
- Run `dotnet test OpenCodeAvalonia.sln --filter "Risk=TranscriptRendering"`.
- Run `dotnet test OpenCodeAvalonia.sln --filter "Risk=TranscriptScroll"`.
- Run `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` as appropriate for a code-changing lane.
- Treat UI/manual text-selection smoke as manual/operator-owned unless the user explicitly delegates that exact UI launch.

## Remaining Risks And Open Questions

- Exact `SelectableTextBlock` AXAML namespace and compile behavior still need implementation-mode proof in this repo.
- Selection drag and wheel-over-selectable-child behavior are not directly covered by current tests.
- Touch panning versus text selection may need manual or targeted UI-level validation if touch is in scope.
- Code-block token text selection could be awkward because each token is a separate text element; whole-line selection may not work without a larger code rendering change, which is not recommended in the first slice.
- Keyboard focus behavior inside selectable text may alter how Up/Down/Page/Home/End reach transcript scroll handling.
- Future virtualization could recycle selected text visuals and lose selection; current non-virtualized host avoids that risk for now.

## Final Recommendation

The later implementation should narrowly replace user-visible transcript `TextBlock` leaves with Avalonia `SelectableTextBlock`, preserving every existing layout and theme property and keeping the current `ScrollViewer` plus non-virtualizing `ItemsRepeater` architecture unchanged. Do not use read-only `TextBox`, custom selection overlays, WebView/rich document surfaces, cross-message selection, or virtualization changes in the same slice.

## Validation Record

- `git diff --check`: passed for tracked diff; tracked diff is empty because this lane adds one untracked Markdown file and does not stage or commit it.
- `git diff --no-index --check /dev/null plans/2026-05-29-transcript-selectable-text-investigation.md`: passed; no whitespace errors reported for the new Markdown file.
- Conflict-marker scan for `plans/2026-05-29-transcript-selectable-text-investigation.md`: passed; no unresolved conflict markers reported.
- `git status --short`: passed for scope review; only `plans/2026-05-29-transcript-selectable-text-investigation.md` is changed.
- Product build/test suites: not applicable for this docs-only investigation lane and explicitly out of scope for this turn.
