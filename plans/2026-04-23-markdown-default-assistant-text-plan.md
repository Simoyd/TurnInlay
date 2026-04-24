# 2026-04-23 Markdown Default Assistant Text Plan

## Status
Completed

## Why This Plan Exists
The control has a structured Markdown renderer, but live OpenCode assistant text can arrive as plain upstream text parts without `format: "markdown"` or `markdown: true` metadata. That means real assistant responses can show raw Markdown syntax even though fake-session tests pass.

This plan narrows the fix to runtime normalization and docs: assistant text from the built-in OpenCode runtime should default to Markdown-capable text because OpenCode assistant responses are Markdown-shaped by convention, while hosts can still disable built-in Markdown rendering through `FeatureToggles.ShowMarkdown`.

## Worktree
- path: `C:\Users\operator\source\repos\worktrees\OpenCodeAvalonia-markdown-default-assistant`
- branch: `ai/markdown-default-assistant`
- constraint: this is the only worktree for this thread; do not create another

## Authority Inputs
- `AGENTS.md`
- `docs/architecture/current-state.md`
- `docs/architecture/product-boundary.md`
- `docs/architecture/repo-map.md`
- `docs/reference/control-contract.md`
- `plans/2026-04-23-explicit-markdown-and-rendering-polish-lock-plan.md`
- current runtime/control/tests under `src/` and `tests/`

## Assumptions And Unknowns
Assumptions:
- upstream OpenCode assistant responses are Markdown-shaped text by convention even when the payload lacks explicit format metadata
- treating assistant text as Markdown is the least surprising default for the built-in black-box path
- user text should remain plain unless upstream explicitly marks it Markdown
- system/runtime notices should remain plain unless explicitly marked Markdown
- the existing safe block-oriented renderer remains acceptable for this fix

Unknowns:
- whether future upstream versions will add explicit format metadata consistently
- whether some provider/tool assistant text should intentionally remain plain text; the `ShowMarkdown` toggle remains the opt-out
- whether inline styling should be upgraded later with richer Avalonia inline spans or a proper parser

## Scope
In scope:
- default built-in runtime assistant `text` parts to `OpenCodeTextFormat.Markdown` when upstream omits explicit text-format metadata
- preserve explicit upstream `format` / `markdown` hints when present
- preserve plain rendering for user/system/tool-adjacent text unless explicitly tagged Markdown
- add focused runtime coverage for the live upstream no-format case
- add focused control coverage proving defaulted runtime assistant Markdown reaches structured rendering
- update docs to describe the real behavior and current renderer limits

Out of scope:
- adding a full CommonMark parser
- adding inline bold/italic/code/strike styled spans
- rendering raw HTML as live UI
- changing public control API shape
- changing sample-host product boundaries

## Design Decision
The supported built-in OpenCode runtime adapter will normalize assistant text as Markdown by default when upstream does not provide format metadata. This changes the default interpretation at the adapter boundary, not the control API.

The control still renders Markdown only when both `SupportsMarkdown` and `FeatureToggles.ShowMarkdown` are enabled. That preserves host opt-out behavior and keeps advanced host-provided sessions explicit: they can still choose `PlainText` or `Markdown` per text part.

## Work Board
- [x] status: completed | owner: thread implementation agent | file scope: `src/OpenCodeAvalonia.Runtime/OpenCodeRuntimeSession.cs` | deliverable: assistant no-format text defaults to Markdown | verification: runtime parser tests | blocker: none | done-when: live upstream-shaped assistant text becomes Markdown-capable
- [x] status: completed | owner: thread implementation agent | file scope: `tests/OpenCodeAvalonia.Runtime.Tests`, `tests/OpenCodeAvalonia.Controls.Tests` | deliverable: focused regression coverage | verification: targeted tests and full test suite | blocker: none | done-when: tests fail on old behavior and pass on new behavior
- [x] status: completed | owner: thread implementation agent | file scope: `docs/architecture/current-state.md`, `docs/reference/control-contract.md`, this plan | deliverable: durable docs reflect real Markdown default and limitations | verification: doc review plus build/test output | blocker: none | done-when: docs no longer imply upstream metadata is required for built-in assistant Markdown

## Validation Target
- `dotnet build OpenCodeAvalonia.sln`
- `dotnet test OpenCodeAvalonia.sln`

## Validation Results
- `dotnet build OpenCodeAvalonia.sln` passed.
- `dotnet test OpenCodeAvalonia.sln --no-build --filter "AssistantTextWithoutExplicitFormatDefaultsToMarkdown|UserTextWithoutExplicitFormatRemainsPlainText|RuntimeDefaultedAssistantMarkdownRendersStructuredBlocks"` passed after the worktree was built.
- `dotnet test OpenCodeAvalonia.sln` passed.
- One earlier full-suite run had a transient timeout in `LatestAutosaveRestoresIntoFreshSessionFromStorageRoot`; the exact test passed on rerun, and a subsequent full-suite rerun passed.

## Outcome
- Built-in runtime assistant `text` parts now default to `OpenCodeTextFormat.Markdown` when upstream omits explicit text-format metadata.
- Explicit upstream `format` and `markdown` hints still override the default, including plain-text opt-out hints.
- User text remains plain by default.
- Docs now describe the real default and the renderer's current block-oriented limitations.
