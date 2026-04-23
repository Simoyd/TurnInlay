# 2026-04-23 Explicit Markdown And Rendering Polish Lock Plan

## Status
Completed

## Why This Plan Exists
The active forward plan identifies `Explicit Markdown And Rendering Polish` as the next remaining work piece.

The transcript performance baseline is now landed, which makes it practical to add explicit markdown support and broader rendering polish without building on top of unstable transcript plumbing.

This separate plan narrows that work into one bounded execution unit so an implementation agent can move end-to-end without reopening settled runtime, restore, packaging, or sample-boundary decisions.

This is the focused execution authority for the current forward work piece.

## Outcome
- `OpenCodeAvalonia.Core` now models markdown explicitly through `OpenCodeTextFormat` on text-bearing message parts, `SupportsMarkdown` in session capabilities, and `ShowMarkdown` in feature toggles.
- `OpenCodeAvalonia.Runtime` now preserves explicit markdown metadata when upstream payloads surface `format`/`markdown` hints.
- `OpenCodeAvalonia.Controls` now renders markdown-formatted text into safe structured text/code blocks on top of the stabilized transcript pipeline, without introducing a browser/document model.
- fenced code blocks now expose copy affordances plus lightweight syntax highlighting.
- diagnostics and message actions are now more polished through structured diagnostics chips, code-block copy, and open-external affordances wired through the existing normalized event model.
- bounded markdown parse/render caching now complements the existing per-message render cache.
- focused core/control tests and the required solution-wide build/test validation now pass.

## Authority Inputs
- `AGENTS.md`
- `docs/architecture/current-state.md`
- `docs/architecture/product-boundary.md`
- `docs/architecture/repo-map.md`
- `docs/reference/control-contract.md`
- `plans/2026-04-22-post-workpiece-3-rebaseline-plan.md`
- current code in `src/OpenCodeAvalonia.Core`, `src/OpenCodeAvalonia.Controls`, and relevant tests

## Scope
In scope:
- make markdown an explicit structured contract/rendering concern
- add markdown capability/toggle support in the normalized model
- implement markdown rendering on top of the stabilized transcript/update pipeline
- add bounded markdown/render caching
- add code-block copy plus syntax highlighting support
- improve diagnostics rendering and message actions in the same pass
- add markdown/render-focused tests
- keep durable docs current in the same turn

Out of scope:
- runtime packaging work
- sample/reference integration work
- advanced-mode hardening
- broad runtime/restore changes
- raw HTML rendering or a browser-like content model

## Confidence
- overall confidence for this work piece with the locked decisions below: `90%`
- explicit markdown contract shape: `93%`
- markdown renderer integration on the current transcript pipeline: `88%`
- bounded markdown/render cache design: `87%`
- code-block copy and highlight support: `84%`
- diagnostics/message-action polish scope: `82%`
- markdown/render-focused tests: `90%`

The main remaining uncertainty is implementation detail around renderer/tooling choice for syntax highlighting, not the product boundary.

## Locked Decisions

### 1. Markdown Is Explicit Structured Text
- Markdown is not renderer-only anymore.
- For this pass, markdown should be modeled as a format/flag on text content rather than a separate standalone content kind.
- That keeps markdown explicit while preserving the “text-adjacent” content model.

Execution default:
- prefer a `TextFormat`/`RenderKind`-style field or equivalent on text-bearing message parts rather than introducing a completely separate markdown-only part type

### 2. No Raw HTML Rendering
- Markdown rendering should remain safe and text-adjacent.
- Do not render raw embedded HTML as live UI/DOM-like content.
- Unsupported raw HTML should remain plain text or otherwise be neutralized safely.

### 3. Code Blocks Need Copy + Highlight
- Render fenced code blocks clearly.
- Include copy affordances.
- Include syntax highlighting in this pass if it can be done within the current control boundary and without pulling in browser-like behavior.

### 4. Diagnostics And Message Actions Are In Scope
- This pass is not just markdown output.
- Diagnostics presentation and message action polish should be improved in the same pass.
- “More ambitious” here still means within the current product boundary, not inventing shell/workbench features.

### 5. Keep Existing Product Boundaries Intact
- no embedded editor/browser/viewer
- no raw HTML/web-surface rendering model
- no sample code in this pass
- no advanced-mode hardening in this pass
- no widening of the supported product boundary to solve rendering concerns

## Implementation Shape

### Required contract work
- `OpenCodeAvalonia.Core`
  - add explicit markdown-capable text format/render metadata to the normalized model
  - add markdown capability/toggle support in `OpenCodeSessionCapabilities` / feature toggles as needed
  - keep the contract text-adjacent; do not introduce a browser/document model

### Required control/render work
- `OpenCodeControlViewModel`
  - map markdown-capable content into explicit render states
  - preserve bounded render cache behavior on top of the transcript baseline
- `OpenCodeControl` / XAML
  - render markdown-capable content distinctly from plain text
  - add code-block copy actions and syntax highlighting
  - improve diagnostics presentation beyond raw `key: value` strings
  - complete obvious message actions, including any currently missing open-external affordances that fit the current action model

### Required tests
- mixed transcript rendering for plain text vs markdown-formatted text
- fenced code block rendering
- copy action for code blocks
- syntax highlighting presence/shape at the intended abstraction level
- diagnostics rendering behavior
- message action behavior in markdown-capable messages
- bounded markdown/render cache behavior

### Avoid in this pass
- building a general HTML renderer
- building browser-like interactive content
- changing runtime packaging or sample/reference work
- turning markdown support into a shell feature instead of a transcript-rendering feature

## Validation Expectations
- `dotnet build OpenCodeAvalonia.sln`
- `dotnet test OpenCodeAvalonia.sln --no-build`
- targeted control tests for:
  - explicit markdown-capable message rendering
  - mixed transcript rendering with text/reasoning/tools/files/markdown-capable text
  - fenced code block rendering and copy behavior
  - syntax highlighting behavior
  - diagnostics rendering behavior
  - message-action behavior
  - bounded markdown/render cache behavior

## Required Docs Changes
- `docs/architecture/current-state.md`
  - updated markdown/rendering truth after the pass
- `docs/reference/control-contract.md`
  - explicit markdown contract/capability/toggle wording
- `plans/2026-04-22-post-workpiece-3-rebaseline-plan.md`
  - work piece `3` confidence and execution authority note

## Work Board
- [x] status: completed | owner: root | file scope: `src/OpenCodeAvalonia.Core`, `src/OpenCodeAvalonia.Controls`, tests | deliverable: explicit markdown contract shape and renderer integration | verification: targeted core/control tests plus full solution build/test | blocker: none | done-when: markdown is a real structured transcript feature
- [x] status: completed | owner: root | file scope: `src/OpenCodeAvalonia.Controls`, tests | deliverable: code-block copy/highlight and bounded markdown/render caching | verification: targeted control tests plus full solution build/test | blocker: none | done-when: markdown rendering is polished and bounded
- [x] status: completed | owner: root | file scope: controls/docs/plan | deliverable: diagnostics/message-action polish and durable docs updates | verification: tests + doc review | blocker: none | done-when: rendering polish is honest in code and docs

## Validation Results
- `dotnet build OpenCodeAvalonia.sln`
- `dotnet test OpenCodeAvalonia.sln --no-build`

## Done When
- markdown is an explicit structured contract/rendering concern rather than only a renderer decision over plain text
- markdown stays text-adjacent and does not render raw HTML as live content
- fenced code blocks render clearly with copy and highlighting support
- diagnostics and message actions are materially more polished within the current boundary
- markdown/render-focused tests exist and pass
- docs and the active forward plan reflect the new markdown/rendering truth
