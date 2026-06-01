# Markdown Rich Selection Completion Max-Confidence Plan

## Status

- Phase: implementation pass complete in working tree; local commit intentionally deferred by user request.
- Last updated: 2026-06-01.
- Current confidence: high for the architecture and default product behavior after six read-only investigate/xhigh review lanes.
- Next action: review uncommitted implementation, then hand off to a separate commit lane.

## Goal

Finish the three deferred Markdown selection items and address the screenshot boundary issue:

1. Rich inline visual styling while preserving native selection.
2. Nested/loose list joining once copied/selected text preserves visible list fidelity.
3. Link text selection through ordinary prose, with modified-click open behavior instead of link text acting as a selection boundary.
4. The screenshot case where a `## Text Formatting` heading and the following paragraph with bold/italic/strike/inline-code/link content cannot be selected through as one continuous ordinary text surface.

## Human Decisions

None for the conservative implementation path.

The plan defaults to the behavior the user suggested: ordinary click/drag selects text, while `Ctrl+click` on Windows/Linux and `Cmd+click` on macOS opens an accepted inline Markdown link through the existing host-routed external-open path.

Future human decisions are required only if the desired behavior changes to ordinary-click-to-open links, removing all keyboard-accessible link-open affordances, live image/media rendering, raw HTML rendering, Mermaid/math rendering, exact source-blank-line preservation beyond rendered output, or a custom/global selection engine.

## Explicit Non-Goals

- Do not add a custom cross-control/global selection engine.
- Do not reintroduce parent pointer forwarding, overlay selection, synthetic selection ranges, or custom clipboard aggregation.
- Do not use a WebView/browser/HTML renderer, third-party Markdown UI control, or Avalonia Pro Markdown control.
- Do not make raw HTML, images, Mermaid, math, unsafe links, or media active.
- Do not expose Markdig types or new rich-selection token types through Core/runtime/public APIs.
- Do not merge selection across normalized message, non-text part, tool, generated-context, reasoning, file, child-session, code, table, quote/callout, rule, unsupported/chromed fallback, or other distinct transcript surfaces.

## Authority Inputs

- `AGENTS.md`: worktree flow, multi-agent planning, product boundary, validation wording, manual UI launch limits.
- `docs/reference/transcript-projection.md`: current transcript projection and selection behavior.
- `docs/reference/control-contract.md`: public control/runtime contract.
- `docs/architecture/current-state.md`: current implementation truth.
- `plans/2026-06-01-markdown-selection-tokenization-maximization-plan.md`: landed conservative selection-tokenization route and defaults.
- `plans/2026-06-01-markdig-markdown-rendering-max-confidence-plan.md`: Markdig renderer implementation evidence.
- `plans/2026-05-31-rich-prose-selection-max-confidence-plan.md`: original `SelectableRichProseText` native owner proof.
- `plans/2026-05-31-transcript-selection-regression-investigation.md`: native-selection pivot and anti-custom-selection warning.

## Max-Confidence Review Lanes

| Lane | Task/session | Lens | Material outcome |
| --- | --- | --- | --- |
| 1 | `session-id-0563` | Current code/root cause for screenshot | Screenshot boundary is most likely the accepted `https://github.com` link, because link-bearing paragraphs are still non-joinable; bold/italic/strike/inline-code are not current boundaries. |
| 2 | `session-id-0562` | Avalonia native selection and inline links | Use styled `Run`s plus owner-level text-offset span hit testing; avoid inline buttons/`InlineUIContainer`; open on modifier release after no drag. |
| 3 | `session-id-0561` | Markdig rich inline/list model | Add an internal canonical text-run model with link span ids, style flags, list indentation, task markers, fallback reasons, and selected-text invariants. |
| 4 | `session-id-0560` | UX/accessibility/product semantics | Plain click and drag select; Ctrl/Cmd-click opens; keyboard/context open/copy-link path must exist before removing visible link buttons. |
| 5 | `session-id-0559` | Architecture/sequencing/performance | Evolve existing view items; stage as rich model -> inline styling -> list fidelity -> link-through -> visual proof. |
| 6 | `session-id-0558` | Validation and acceptance | Gate with renderer/classifier tests, headless selection/copy, link-routing tests, boundary regressions, risk groups, and manual visible-highlight checklist. |

## Screenshot Diagnosis

The screenshot payload contains ordinary inline formatting plus an accepted Markdown link:

```markdown
# Complex Markdown Example

## Text Formatting

This paragraph includes **bold text**, *italic text*, ***bold italic text***, ~~strikethrough text~~, `inline code`, and a [link to GitHub](https://github.com).
```

The most likely current boundary is the accepted link:

- Inline bold/italic/bold-italic/strikethrough/inline code are currently flattened into text and do not create controls.
- The `https://github.com` target is accepted, so the renderer creates external-open metadata and the block is classified as interactive.
- The grouping classifier correctly treats interactive blocks as boundaries today, so the heading and paragraph cannot join.
- If the actual UI literally shows raw `#`, `**`, and `[label](url)` syntax, that is a separate raw/plain Markdown path to diagnose: Markdown may be disabled, unsupported by capabilities, or the message part may be plain text. This plan should add a screenshot-payload test for the Markdown-enabled path and a raw-fallback diagnostic test, but it must not parse all plain text as Markdown without a product decision.

## Defaults Locked By This Plan

- **Text-first links:** inline Markdown link labels are selectable text. Plain click and drag select text; they do not open links.
- **Modified-click open:** `Ctrl+click` on Windows/Linux and `Cmd+click` on macOS opens the exact accepted target under the pointer through the existing `ExternalOpenRequested`/`HostBridge` path.
- **Open on release only:** modifier open happens on pointer release only when press/release are on the same link span, pointer movement stayed below drag threshold, and selection was not created or updated.
- **Keyboard/accessibility path required:** before removing separate link buttons, provide a keyboard-reachable action such as a context menu or focused-owner link menu with `Open link`, `Copy link target`, and `Copy link text`.
- **Target disclosure required:** visible/tooltip/help/context text must expose the real target, not only the Markdown label.
- **Copied text is rendered text:** selection/copy includes the visible link label, not hidden URL text, unless a dedicated copy-link-target action is invoked.
- **Native owner only:** selectable rich Markdown stays inside `SelectableRichProseText`/native `SelectableTextBlock` with `Text = null`, top-level `Run`s, and newline text separators.
- **No inline controls:** do not use `Button`, `HyperlinkButton`, `InlineUIContainer`, overlay buttons, or chip controls for prose links or inline code if that fragments selection.
- **Fail closed for hit testing:** if link span offsets or `TextLayout.HitTestPoint` mapping are unreliable, keep the current boundary/button behavior for that block rather than risking wrong-target opens.
- **List fidelity before joining:** nested/loose lists can join only after visible and copied text include indentation, markers, ordered starts, task markers, and continuation indentation.

## Target Internal Model

Introduce an internal Controls-only normalized rich text model before altering behavior. Suggested shape:

| Concept | Required data |
| --- | --- |
| Rich line | Rendered text, line role, heading level, list depth, continuation kind, surface facts, source order. |
| Rich span | Text, style flags, role, optional link id, optional fallback reason, source span for tests only. |
| Link span | Link id, text start/length in the owner text, label text, real target, open kind, source kind, safety classification. |
| List marker span | Marker text, ordered/unordered/task marker kind, depth, continuation indentation. |
| Fallback metadata | Parser/over-budget/block-budget/inline-truncation/link-overflow/unknown/unsupported reason. |

Keep this model internal to `OpenCodeAvalonia.Controls`. It may evolve `OpenCodeTextBlockViewItem` rather than replacing the current kind/template system. Existing code/table/quote/table/rule/fallback surfaces should continue using their specialized paths.

## Implementation Stages

### Stage 1 - Canonical rich line/span model with no visual behavior broadening

- Add internal span/line records and selected-text invariants.
- Keep current visible rendering and boundary behavior while proving the model reproduces existing `DisplayText`/copy text.
- Preserve all existing surface facts and fallback facts.
- Keep message id binding late; do not add public/Core contracts.

Exit criteria:

- Renderer/unit tests prove the rich model text equals current rendered text for paragraphs, headings, ordered/unordered/task lists, links, images, entities, raw HTML literals, and fallbacks.
- Existing boundary tests still pass.

### Stage 2 - Rich inline visual styling inside native selectable owners

- Render emphasis, strong, strong+emphasis, strikethrough, inline code, entities, headings, list markers, task markers, and link labels as native `Run` spans.
- Keep `Text = null`, top-level `Run`s, newline characters for block separation, and no `LineBreak` unless independently re-proven safe.
- Coalesce adjacent same-style spans.
- Use visually modest inline code styling that remains text-only; if chip/background styling requires controls or breaks selection, defer chip styling and keep monospace/text decoration only.
- Ensure single styled paragraphs/headings/list lines can render through the rich owner so styling is not lost just because the island has one block.

Exit criteria:

- Headless tests prove selection/copy through mixed bold/italic/bold-italic/strike/inline-code/entity text returns exact rendered text.
- Visual structure tests prove no extra selectable owners or inline controls were introduced.

### Stage 3 - Nested and loose list fidelity, then joining

- Preserve list depth, ordered starts, unordered markers, task markers, and continuation indentation as selectable text spans.
- Represent loose/multi-paragraph continuations with visible/copyable continuation indentation before joining them to surrounding list/prose text.
- Split at child code, table, quote/callout, rule, accepted link action if link-through is not yet implemented, and fallback/chrome surfaces.
- Join nested/loose list text only after selected/copied text is readable and faithful.

Exit criteria:

- Tests cover ordered starts, nested mixed lists, loose multi-paragraph list items, task markers, continuation indentation, child hard-surface boundaries, and exact selected/copied text.

### Stage 4 - Inline selectable links and modified-click open

- Store accepted inline link spans in the rich owner instead of making the containing text block non-joinable.
- Style links as text runs, usually accent foreground and underline.
- Use owner-level hit testing from pointer location to text offset, then text offset to link span.
- Plain click and drag keep native selection behavior.
- `Ctrl+click`/`Cmd+click` opens on release only after the no-drag/same-span checks pass.
- Route opens through the existing external-open request path with the same `MessageId`, `SourceSurface = MarkdownLink`, target, display name, kind, and display context semantics as current buttons.
- Keep unsafe links and images inert. Image targets, including accepted-looking `https`, `file`, Windows path, and relative targets, remain placeholders unless a future product decision changes image policy.
- Replace persistent per-link button rows only after a keyboard/context alternative is implemented and tested. A temporary compatibility path may keep buttons while inline spans are introduced, but final acceptance for link-through selection must not leave link buttons as intervening text-flow boundaries between ordinary prose blocks.

Exit criteria:

- Drag-select from heading/prose through link text into following prose copies visible label text and does not open.
- Plain click on link text does not open.
- Ctrl/Cmd-click opens exactly one host-routed request for the exact link target.
- Ctrl/Cmd-drag does not open.
- Wrapped link text hit testing opens the correct target.
- Duplicate labels, duplicate targets, multiple links in one paragraph, reference links, bare autolinks, angle autolinks if supported, unsafe schemes, and link-overflow fallback are covered.

### Stage 5 - Screenshot payload and visual proof

- Add a deterministic test for the screenshot payload in Markdown-enabled rendering.
- Expected final behavior: heading, formatting paragraph, inline styles, inline code, and link label are one ordinary native selectable island unless a real hard surface intervenes.
- Add raw/plain fallback diagnostic coverage if the literal `#`/`**`/`[label](url)` path is observed.
- Keep manual desktop visible-highlight validation separate unless explicitly delegated.

Exit criteria:

- Automated headless selected text proves the screenshot payload can be selected continuously through the link label without opening.
- Manual/operator checklist remains available for visible-highlight confirmation.

## Acceptance Criteria

- Rich inline styling is native text styling only and does not fragment selection.
- Nested/loose lists join only after visible and copied text fidelity is proven.
- Inline Markdown links are selectable text and no longer create selection boundaries in ordinary prose.
- Link activation requires Ctrl/Cmd-click or an explicit keyboard/context action; plain click/drag does not open.
- External opens remain host-routed and preserve current request metadata and target disclosure.
- Unsafe links, raw HTML, images, Mermaid, math, unknown extensions, and fallback/truncation content remain inert/fail-closed.
- Code, tables, quote/callout chrome, rules, unsupported/chromed fallbacks, non-text parts, tool/generated-context/reasoning/file/child-session surfaces, and message boundaries remain boundaries.
- Public/Core contracts do not expose Markdig or internal rich-selection model types.

## Validation Strategy

Required implementation validation:

- `dotnet build OpenCodeAvalonia.sln`.
- `dotnet test OpenCodeAvalonia.sln --filter "Risk=TranscriptRendering"`.
- `dotnet test OpenCodeAvalonia.sln --filter "Risk=TranscriptScroll"` because grouping and line/list rendering can affect wrapping, row height, realization, and scroll anchoring.
- `dotnet test OpenCodeAvalonia.sln --filter "Risk=ControlRichSurface"` because link/open affordances and message/action surfaces change.
- `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"`.
- `git diff --check` and changed-file conflict-marker scan.

Recommended focused tests before broad validation:

- Renderer tests for rich span offsets and selected text.
- `SelectableRichProseText` tests for styled runs and no extra owners.
- Headless drag/copy tests across rich inline formatting, nested/loose lists, and link spans.
- External-open tests for Ctrl/Cmd-click and keyboard/context actions.
- Negative tests for plain click, drag, Ctrl/Cmd-drag, unsafe schemes, image targets, code/table/quote/rule/fallback/message boundaries.

Manual/operator checklist:

- Drag-select across the screenshot payload and verify continuous visible highlight.
- Drag across styled inline spans and wrapped link text.
- Ctrl/Cmd-click link text and verify host-routed open.
- Verify link target disclosure and keyboard/context actions.
- Verify boundaries at code, table, quote/callout, rule, fallback, non-text part, and message transitions.

## Risks And Guardrails

| Risk | Guardrail |
| --- | --- |
| Wrong target opens from bad hit testing | Use exact span offsets, no-drag same-span release checks, and fail closed to current boundary behavior. |
| Native selection regression | Keep a single `SelectableTextBlock` owner; no inline controls, overlays, or pointer forwarding. |
| Accessibility regression after removing buttons | Add keyboard/context link actions before removing button rows from the text flow. |
| Misleading nested-list copy text | Preserve indentation/continuation text before joining nested/loose lists. |
| Inline code chip breaks selection | Keep inline code as text styling unless text-only chip styling is proven safe. |
| Scope creep to browser/editor | Keep host-routed opens, no WebView, no HTML renderer, no live images/math/Mermaid. |
| Overclaiming manual proof | Report automated/headless proof separately from manual desktop visible-highlight proof. |

## Manual Blocker And Bypass Ledger

| Item | Status | Notes |
| --- | --- | --- |
| Manual desktop visible-highlight proof | Not run | Operator-owned unless explicitly delegated. Automated headless selection/copy can pass without claiming subjective desktop highlight quality. |
| Formal accessibility validation | Out of scope | Add obvious keyboard/context affordances and automation/help text; formal pass remains separate. |
| Exact screenshot runtime state | Unknown | If screenshot displayed raw Markdown syntax literally, implementation must diagnose markdown-disabled/plain fallback separately and not auto-promote plain text to Markdown. |
| Link keyboard affordance replacement | Satisfied for rich prose; fallback buttons retained | Context/focused-owner link actions are implemented for ordinary rich prose, and visible buttons remain only for non-prose external-target rows and unsupported/fallback surfaces. |
| Native link hit-test reliability | Automated proof added | Owner-level link span hit testing now checks actual link glyph bounds instead of clamping to the nearest text position. Headless Ctrl/Cmd-click, Ctrl/Cmd-drag no-open, duplicate/multiple link targeting, wrapped-link targeting, and blank-space fail-closed coverage were added; manual desktop visible proof remains not run. |

## Lifecycle Ledger

| Step | Status | Notes |
| --- | --- | --- |
| Prior Markdig rendering and first selection-tokenization slice | Done | Landed on `origin/dev` through commit `8572850`. |
| User promoted deferred items | Done | User explicitly requested rich inline styling, nested/loose list joining, link-through selection, and screenshot boundary planning. |
| Planning worktree created | Done | `/home/operator/source/repos/worktrees/OpenCodeAvalonia-markdown-rich-selection-plan` on `ai/markdown-rich-selection-plan`. |
| Max-confidence lanes | Done | Six read-only investigate lanes reviewed root cause, Avalonia link selection, Markdig model, UX/accessibility, architecture sequencing, and validation. |
| Plan artifact | Done | This file. |
| Product implementation | Done | Added internal rich line/span/link models, rich native inlines, nested/loose list indentation joining, inline link labels inside rich prose islands, context open/copy actions, and host-routed rich-link open handling. The remaining button fallback is limited to non-prose external-target rows and unsupported/fallback cases outside ordinary rich prose. |
| Review-blocking fixes | Done | Removed neighbor-gated inline-link grouping so ordinary single, leading, and consecutive link-bearing prose uses rich owners; replaced nearest-position link hit testing with glyph-bound fail-closed checks; preserved combined link+strikethrough decorations; prefixed joinable loose list-continuation rich-link paragraphs before grouping; added routing/input/grouping/list-continuation tests; refreshed current docs. |
| Validation | Done | After first review fixes, focused new rich-link tests passed (`4/4`), `dotnet build OpenCodeAvalonia.sln -m:1` passed with `0` warnings/errors, `Risk=ControlRichSurface` passed (`13/13`), `Risk=TranscriptScroll` passed (`15/15`), and exact conflict-marker scan passed after excluding a Markdown setext heading false positive. After the second review list-continuation/docs fixes, the focused list-continuation regression passed (`1/1`), `Risk=TranscriptRendering` passed in Controls tests (`46/46`), broad `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` passed across all projects (`914/914`), and `git diff --check` passed. |
| Commit handoff | Pending | User explicitly requested no commit in this lane. |

## Implementation Handoff

Implement as staged code slices. Start with the internal rich line/span model and tests before changing visuals. Do not attempt link-through by making button-bearing blocks joinable; instead move link labels into the selectable text owner with link span metadata and modified-click/context open behavior. Keep each slice runnable, validated, and committed before broadening to the next stage.
