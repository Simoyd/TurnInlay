# 2026-06-11 Markdown Typography And Spacing Plan

## Status

- Phase: final clipping/selection/scroll fixes committed in `23d5f55f287d2b4ca2583bc9d4e8d4f6169ba790`; focused and fast validation passed
- Branch: `ai/markdown-source-boundaries`
- Worktree: `/home/operator/source/repos/worktrees/OpenCodeAvalonia-markdown-gap-selection`
- Next action: wait for authorized integration/merge closeout; do not push, merge, or clean up without explicit authorization. Manual GUI comparison remains `not run` in this lane.

## Goal

Improve professional Markdown visual rhythm and title hierarchy inside `OpenCodeControl` transcript rendering while preserving current transcript selection, copy, link-routing, compact-density, hard-boundary, and source blank-line logical behavior.

The immediate user-visible problems are:

- H1/title text is not visually distinct enough from H2/section headings in grouped rich prose.
- Heading followed by paragraph/list after an explicit Markdown blank line feels like a full blank row; ChatGPT/common chat renderers use a tighter post-heading gap.
- Spacing needs a full block-pair treatment rather than one-off fixes for the screenshot cases.

## Authority Inputs

- `AGENTS.md`
- `docs/reference/transcript-projection.md`
- `docs/reference/control-contract.md`
- `docs/architecture/current-state.md`
- `plans/README.md`
- `plans/2026-06-10-markdown-source-blank-line-boundaries-plan.md`

## UI Affordance Precedent Brief

### External Precedent

- GitHub Markdown and VS Code Markdown preview use strong heading hierarchy: H1 materially larger than H2, H2 larger than H3, headings semibold/bold, and document blocks separated by margins rather than raw source-line height.
- ChatGPT-style chat Markdown is more compact than full document CSS: headings have clear hierarchy, post-heading spacing is tight, paragraph/list to heading has more breathing room than heading to body, and code/quote/table/rule blocks are distinct but not surrounded by excessive blank rows.
- Common Markdown renderers treat first/last child spacing specially: no extra top gap at the start of rendered Markdown and no gratuitous trailing bottom gap.

### Local Constraints

- This is existing Markdown text projection, not new chrome, icons, toolbar rows, or host shell surface.
- Scope belongs in `src/OpenCodeAvalonia.Controls`; no DebugHost/Zellij-only workaround and no sample orchestration.
- Preserve compact transcript density and avoid full GitHub/VS Code document margins.
- Preserve selectable rich-prose islands, source blank-line logical `\n\n` copy, Ctrl/Cmd-click/context link routing, and fail-closed blank-row link behavior.
- Keep code, table, quote/callout, horizontal-rule, fallback, message, and action boundaries hard unless a later explicit selection project changes that.

### Recommendation

- Adopt compact chat-document typography.
- Keep body near the current 15px / 20px rhythm.
- Make H1 clearly larger than H2 in both standalone-heading and grouped-rich-prose paths; use approximately H1 21-22, H2 18, H3 16, H4+ body-size semibold as the first implementation target.
- Replace uniform/full-line visual source gaps with pair-aware visual gap height while preserving logical selected/copied text. Source blank lines remain logical `\n\n`; their visual height should depend on the adjacent block classes.
- Add resource-backed spacing tokens or an internal spacing classifier rather than hard-coding random pixel values at call sites.

### Rejected Alternatives

- Full GitHub/VS Code document margins: too spacious for transcript density.
- Flat semibold 15px headings: current visible issue.
- Global line-height changes: affect everything and do not solve pair nuance.
- Splitting every Markdown block into independent controls for margins: risks selection/link regressions.
- WebView/HTML Markdown renderer or new heading chrome/anchor icons: outside current control boundary and unnecessary.
- Visual-only source blank rows that do not participate in selection/copy: conflicts with the source blank-line selection work.

### Accessibility And Validation

- Heading hierarchy should use size and weight, not color alone.
- Preserve keyboard/context link access, native-ish selection behavior, message-level copy, and code-copy actions.
- Automated validation should cover typography resources, headless layout ranges, selection/copy text, and link fail-closed behavior.
- Manual visual validation is required before claiming screenshot parity; status is currently `not run`.

## Current Implementation Findings

- Standalone headings expose `HeadingFontSize`: H1 22, H2 18, H3 16, H4+ body-sized semibold in `OpenCodeTextBlockViewItems`.
- Grouped rich prose uses one `SelectableRichProseText` owner with `FontSize=15`; heading runs now get per-level heading font sizes, but the follow-up screenshot showed the owner could still keep the body `LineHeight=20`, which clips/visually separates wrapped H1/H2-ish glyphs.
- Spacing is now a previous/next block-pair model for compatible Markdown prose, but rich-prose line metrics still need heading-aware owner line height rather than a global body line-height change.
- Source blank-line behavior now has a logical layer for selection/copy. That layer should be retained, but its visual gap height should become pair-aware instead of always feeling like a full empty row.

## Proposed Block Pair Matrix

Use `L = OpenCodeControlMarkdownTextLineHeight` as the reference line height. Initial numeric targets should be implemented through resources or a small internal classifier and then tuned by headless/manual proof.

| Boundary | Initial visual gap target |
| --- | ---: |
| same paragraph soft/wrapped line | 0 |
| H1/H2/H3 heading -> paragraph/list | 0.30-0.40L |
| heading -> heading | 0.40-0.50L |
| paragraph/list -> heading | 0.65-0.80L |
| paragraph -> paragraph with explicit source blank | 0.45-0.55L |
| paragraph -> list | 0.25-0.35L |
| list item -> list item in same group | 0 |
| list group -> paragraph | 0.45-0.60L |
| quote/code/table before/after prose | 0.55-0.70L, not additive with internal padding |
| horizontal rule | about 0.50L above and below plus the 1px rule |
| first Markdown block in message | suppress extra top margin |
| last Markdown block in message | suppress gratuitous trailing bottom margin |
| hard transcript/message/action boundary | keep existing transcript spacing and no cross-control selection bridge |

Important rule: explicit source blank lines affect logical selected/copied text, but their visual space should still use this pair matrix rather than automatic full-line blank rows.

## Implementation Plan

1. Baseline current typography and spacing with a screenshot-style Markdown fixture and a generated all-pairs fixture.
2. Add internal block-role metadata where needed: heading level, paragraph, list group/item, quote, code, table, rule, source blank, hard boundary.
3. Add compact typography for headings inside `SelectableRichProseText`, aligned with standalone heading hierarchy.
4. Add a pairwise visual spacing classifier for compatible rich-prose source gaps and adjacent rendered surfaces.
5. Keep logical source blank-line selection/copy unchanged: prose-to-prose source gaps still copy `\n\n`.
6. Keep hard boundaries hard and avoid a global selection engine.
7. Update `docs/reference/transcript-projection.md`, and update `docs/architecture/current-state.md` if live behavior changes materially.

## Test Plan

### Renderer / Model Tests

- All ordered adjacent Markdown block-pair fixtures preserve expected block order and do not introduce blank paragraph blocks.
- Heading level metadata survives grouped rich prose.
- Compatible prose/source-rich pairs group into selectable prose islands; code/table/quote/hr/fallback/message/action boundaries stay separate.

### Headless Layout Tests

- H1 > H2 > H3 > body hierarchy applies inside both standalone and rich-prose paths.
- Heading -> paragraph/list gap is compact and not a full blank row.
- Paragraph/list -> heading gap is larger than heading -> paragraph/list.
- List items in the same group remain tight; list group -> paragraph has modest separation.
- Code/table/quote/rule boundaries use expected range-based gaps and remain separate surfaces.
- First/last Markdown blocks do not get extra outside margin.

### Selection / Link Regression Tests

- Rich prose source blank-line selection/copy still returns logical `\n\n`.
- Compact visual source gaps still map clicks/drags to logical source-gap positions.
- Blank source-gap areas near links fail closed; adjacent link text still opens and shows link context actions.
- Message-level `Copy all` remains source-preserving.

### Manual / Screenshot Review

- Compare the user screenshot fixture against ChatGPT-style expectations at desktop and narrow widths.
- Include H1-H6, heading/body/list pairs, paragraphs, task/ordered/unordered lists, quotes/callouts, code, table, horizontal rule, links, and source blank lines.
- Manual GUI validation is currently `not run`.

## Validation Plan For Later Implementation

- `git diff --check`
- conflict-marker endpoint scan
- focused new renderer/headless tests by exact name
- `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~OpenCodeMarkdownRendererTests" -m:1`
- `dotnet test OpenCodeAvalonia.sln --filter "Risk=TranscriptRendering" -m:1`
- `dotnet test OpenCodeAvalonia.sln --filter "Risk=ControlRichSurface" -m:1` if link/copy/selectable rich owners are touched
- `dotnet test OpenCodeAvalonia.sln --filter "Risk=TranscriptScroll" -m:1` if row heights/scroll anchoring are materially changed
- `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1`
- Optional UI snapshots only in write mode; manual visual proof remains operator-owned unless explicitly delegated.

## Non-Goals

- No public API expansion unless a later implementation proves a concrete theming need.
- No exact GitHub-perfect Markdown parity, raw HTML rendering, live images/media, Mermaid/math, or WebView migration.
- No custom/global/cross-message selection system.
- No ordinary-click link opening changes.
- No formal accessibility or RC/release readiness claim from this plan.

## Flat Done Ledger

- 2026-06-11: Ran four read-only review lanes covering renderer spacing matrix, UI precedent, tests/validation, and repo contract/docs scope.
- 2026-06-11: Recorded compact chat-document typography recommendation and block-pair spacing matrix.
- 2026-06-11: Recorded implementation/test/validation plan without implementing visual changes.
- 2026-06-11: Implemented grouped and standalone heading hierarchy, internal pairwise Markdown spacing classifier, compact source blank visual gaps, caret-width selected empty source-gap markers, and focused headless tests for rich typography, source-gap copy/selection/link fail-closed behavior, hard-boundary source separators, and adjacent transcript regressions.
- 2026-06-11: Updated `docs/reference/transcript-projection.md` and `docs/architecture/current-state.md` for the live typography/spacing/source-gap selection behavior.
- 2026-06-11: Follow-up fix keeps body-only rich prose on body line height but binds grouped rich prose containing headings to a heading-safe line height, with wrapped-heading/image/escaped-text and transcript grouping assertions that text layout line boxes do not remain at body height.
- 2026-06-11: Ran focused rich-prose/source-gap/link/context validation successfully; fast non-slow solution validation had one unrelated runtime test failure that passed on exact rerun; `git diff --check` and exact conflict-marker scan passed.
- 2026-06-11: Narrow H1→H2 explicit source-gap follow-up adds a roomier 1.25-line title-pair gap while leaving H2→H3 and heading→body compact, with focused rich-prose spacing/copy validation passing.
- 2026-06-11: No-source compatible rich-prose boundaries now use layout-only pair-aware visual gaps inside `SelectableRichProseText` while preserving one native/logical newline for selection/copy; no-source visual gaps fail closed for links and right-click as ordinary non-link message area, while explicit source gaps retain logical `\n\n` copy and selected source-gap markers.
- 2026-06-11: New exact no-source visual gap tests and the requested focused rich-prose/spacing/source-blank/headings filter passed; `git diff --check` and changed-file conflict-marker scan passed.
- 2026-06-11: Heading descender clipping follow-up replaces exact per-line rich-prose visual-gap clipping with per-`TextLine` drawing, reserves any positive shifted bottom overhang in rich-prose measurement, and raises the shared Markdown heading line-height token from 24 to 26 for H1 metric safety across rich and standalone heading paths.
- 2026-06-11: Added focused descender-safe H1-H6, source/no-source gap, styled heading, wrapped H1, and standalone transcript heading tests; exact `FullyQualifiedName~Descender` controls test filter passed.
- 2026-06-11: Requested broader focused rich-prose/spacing/source-blank/screenshot/heading/descender controls filter, `git diff --check`, changed-file conflict-marker scan, and solution `Speed!=Slow` validation all passed.
- 2026-06-11: Post-review blocker fix restores shifted native selected-text background rectangles before per-`TextLine` rich-prose drawing, keeps source-gap selection markers, and relaxes host-resize/task-panel scroll assertions to bounded row drift where heading metric and row-height updates can reflow center anchors without bottom relock; exact selection, exact host-resize, focused rich-prose, and `Risk=TranscriptScroll` validation passed.
- 2026-06-11: Final clipping/selection/scroll fixes were committed locally as `23d5f55f287d2b4ca2583bc9d4e8d4f6169ba790`; integration/merge/push/cleanup remain unauthorized and not done.

## Manual Blocker And Bypass Ledger

| Item | Status | Notes |
| --- | --- | --- |
| Manual visual comparison | Not run | Needed before claiming screenshot parity; this implementation lane did not launch GUI/manual review. |
| Exact numeric spacing approval | Defaulted for implementation start | Use matrix ranges as initial targets; tune with tests/manual review. |
| Formal accessibility validation | Not run / out of scope | Preserve existing keyboard/context paths; formal pass remains later. |
| Implementation | Committed locally | Final clipping/selection/scroll fixes are in `23d5f55f287d2b4ca2583bc9d4e8d4f6169ba790`; manual visual comparison remains outside this lane. |
| Integration/merge closeout | Not authorized / not done | Do not push, merge, rebase, or clean up this task worktree without explicit authorization. |
