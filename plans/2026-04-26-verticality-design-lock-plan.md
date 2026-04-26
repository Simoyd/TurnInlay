# Verticality Design Lock Plan

Date: 2026-04-26

## Status
- Status: implementation complete for the whole-control verticality pass.
- Owner: current OpenCodeAvalonia task thread.
- Branch: `ai/verticality-design-lock`.
- Worktree: `C:\Users\operator\source\repos\worktrees\OpenCodeAvalonia-verticality-design-lock`.
- Deliverable: compact-default whole-control verticality pass across root chrome, toolbar/task chips, transcript groups/details, message footers, diagnostics, composer chrome, docs, and tests.
- Verification: `dotnet build OpenCodeAvalonia.sln` passed; focused footer/control tests passed; final required fast and slow risk-suite validation recorded below.

## Implementation Record
- Whole-control spacing resources now cover touched root chrome, toolbar/status/task chips, transcript group/block/detail spacing, message footer/diagnostics spacing, composer cards/chips/rows, and markdown/code line metrics without adding a public density mode.
- `CompactMode` was confirmed unused outside the inert public property/docs references and was removed without replacement.
- Message footer layout is now two-zone: footer-left diagnostics disclosure when diagnostics exist, and footer-right message action cluster for retry/copy/open where available.
- Message-level `Copy` and latest-user-turn `Retry` are icon buttons with automation names, tooltips, inherited focus visuals, and the original click/event routing.
- Footer-level `Open` remains a text action in the same right-side action cluster.
- Diagnostics no longer render as always-visible chip rows; they are represented by a compact `Debug <count>` footer indicator with hover/focus/click flyout access to the details.
- Composer, command palette, suggestion, approval/question, decision-review, share, attachment, toolbar, task-progress, transcript detail, markdown, and code surfaces were tightened through resources while preserving existing behavior and explicit markdown/code line metrics.

## Rebaseline Summary
- The tight transcript/tool density pass is landed: collapsed tools are dense one-line rows, expanded tools use tight group-box-style detail bubbles, and deterministic live non-compaction work boundaries project as prompt, expandable `Working`, and final output.
- The compaction summary UI pass is landed: deterministic compaction-bearing turns project as prompt, optional expandable `Working`, expandable `Compacted - <summary preview>`, optional expandable `Working`, and final output, with raw fallback for incomplete facts and snapshot preservation for deterministic collapse facts.
- The next verticality implementation must preserve the landed collapse model. Work-span collapse, compaction summary rows, and expandable `Working` rows are no longer speculative future work; they are existing transcript primitives that spacing and footer work must not regress.
- The remaining avoidable verticality is now mostly from whole-control hard-coded spacing, message footer word buttons, always-visible diagnostic chips, root/toolbar/composer chrome, and a dead or unused public `CompactMode` property that conflicts with the declined density-mode direction.
- The implementation target is one compact, usable default control experience, not a terminal transcript and not a host shell redesign.

## User Decisions From Rebaseline
- Diagnostics should move from always-visible chips to a compact footer flyout affordance.
- The first implementation should be a whole-control verticality pass, not only transcript/footer cleanup.
- This repo is still pre-alpha; there is no external compatibility requirement to preserve dead public API. If `CompactMode` is not needed, delete it instead of keeping an inert or mode-implying surface.
- Footer placement is delegated to implementation judgment with consistency as the hard rule. The selected implementation direction is a two-zone footer row: diagnostics on the footer-left, and shared message-level actions on the footer-right for all message roles where layout allows.
- If visual review shows a bottom-right assistant action cluster creates poor ergonomics in the current wide assistant group, the fallback must still keep actions that apply to both user and assistant messages visually consistent across roles rather than preserving accidental role-specific drift.

## Locked Decisions
- Global density modes remain declined. Do not add compact/comfortable mode switches or behavior variants unless a future explicit decision reopens this.
- The default control presentation should be compact by design. Compactness is the baseline, not an opt-in mode.
- Whole-control spacing tokenization is approved for implementation, but only to support one compact default presentation. It must not become a public mode system.
- The existing `CompactMode` property should be removed in the implementation slice after confirming it has no in-repo consumers and no active behavior. Update docs and tests with that removal.
- Broad typography work is allowed only as a compatibility-safe refinement. Use common system-compatible UI typography, avoid font downloads or required branded fonts, and preserve host theme override paths.
- Hover-reveal action footers remain declined. Core message actions must stay discoverable and keyboard/touch accessible.
- Icon-only treatment is approved only for narrow message footer actions such as copy and latest-user-turn retry, with accessible names, tooltips, focus visuals, automation identities, and consistent footer placement.
- Diagnostics may move behind a progressive debug affordance because they are secondary/debug information, not core message actions. The approved shape is a footer-left diagnostics indicator with immediate hover reveal and focus/click access through a flyout.
- Responsive composer modes remain declined. The whole-control pass may tighten and wrap existing composer chrome, but must not add alternate composer modes or breakpoint-driven product behavior.
- Aggressive markdown/code line-height tightening remains declined. Preserve explicit line metrics and avoid changes that risk clipping markdown, fenced code, or syntax-highlighted token text.
- Typography must remain theme-compatible and dynamic. Spacing tokens may provide sane compact defaults, but they must not lock text metrics in a way that prevents future theme overrides.
- Icon vocabulary can be implementation-owned for the first pass. Use simple repo-owned vector/path icons and allow later visual adjustment without changing contracts.
- Share and runtime actions remain slash-command/command-palette actions unless a later targeted design promotes one into visible chrome.

## Current Surface Inventory
- Root/control chrome currently uses hard-coded outer padding, grid row spacing, toolbar panel padding, toolbar status pills, task-progress chips, and composer surface padding in `OpenCodeControl.axaml`.
- Transcript groups currently use one normalized message as one rail/bracket group, with hard-coded group margins, rail/content column spacing, child-block spacing, text-block padding, and detail-bubble padding.
- Tool, `Working`, and `Compacted` rows already follow the desired compact row model. The next pass should resource and tune their spacing, not redesign their deterministic collapse behavior.
- Markdown and fenced code use explicit line metrics to avoid Avalonia under-measurement and clipping. The implementation may centralize these values as resources, but should not squeeze them for density in this slice.
- Diagnostics currently render as wrap-panel chips between message content and message actions. They take vertical space even though diagnostics are secondary/debug information.
- Message footer actions currently render as word buttons: `Retry`, `Copy`, and conditional footer-level `Open`. `Retry` appears only for user messages whose available actions include retry. `Copy` can appear for user and assistant messages. Footer `Open` appears only when the renderer can resolve exactly one primary external target for the whole message.
- Code-block copy buttons, tool-field copy buttons, inline markdown/file open buttons, compaction recall, child-session open, `/share`, `/unshare`, and other runtime actions are separate surfaces and are outside the initial footer-icon conversion scope.
- `CompactMode` previously existed as a public property with no active implementation usage and was removed in this implementation slice under the locked no-density-mode direction.

## Implementation Scope
- Do one whole-control verticality pass across root chrome, toolbar/status/task-progress chrome, transcript groups, transcript child blocks, message footers, diagnostics, compact rows, detail bubbles, and composer chrome.
- Keep the pass verticality-focused. Do not turn it into a new visual redesign, new shell layout, embedded editor/browser/viewer work, runtime behavior work, or transcript collapse rewrite.
- Add spacing and sizing resource keys for touched surfaces. Prefer structural names such as transcript group margin, transcript content gap, detail row padding, detail bubble padding, message footer gap, composer padding, toolbar padding, chip padding, and chrome gutter. Avoid mode-named resources such as compact/comfortable unless a later decision explicitly adds modes.
- Replace hard-coded spacing opportunistically where touched by the whole-control pass, while preserving readability, hit testing, and current accessibility behavior.
- Remove `CompactMode` if implementation confirms it remains unused and behaviorless. This requires removing the public property, updating current docs, and ensuring tests/sample code do not reference it.
- Rework the message footer into a two-zone row: a footer-left diagnostics indicator/flyout when diagnostics are present and enabled, and a footer-right message action cluster for visible message-level actions.
- Convert approved footer actions `Copy` and latest-user-turn `Retry` from word buttons to compact icon buttons. Keep accessible names, tooltips, focus visuals, automation names, and existing event routing.
- Keep footer-level `Open` visible as a text action in the same right-side cluster for now. Do not make open more prominent, do not convert all external-open affordances to icons, and do not redesign external-open routing in this slice.
- Implement the diagnostics footer flyout as debug disclosure, not normal content. It should reveal immediately on pointer hover and support focus/click access for keyboard and touch. The default transcript should not spend vertical rows on diagnostics when the flyout is closed.
- Resource and tune root/toolbar/composer vertical spacing as part of the same pass, but preserve the existing conceptual composer layout, pending approval/question replacement behavior, command palette/suggestion surfaces, provider/model/agent controls, send/stop controls, and context-size line.
- Keep root and composer hit targets usable. Density should come from reducing empty padding, excessive gaps, and redundant borders rather than shrinking controls below practical pointer/keyboard use.
- Preserve markdown/code safety as a hard constraint: any typography or spacing change touching markdown/code blocks must prove that text is not vertically clipped and that fenced-code scrollbars still reserve readable space.

## Explicit Non-Goals
- No host-facing density mode API.
- No compact/comfortable toggle in the reusable control or sample host.
- No retention or implementation of `CompactMode` unless implementation discovers a real needed use that is not a density mode.
- No hover-only access to core message actions.
- No icon-only composer, approval, question, send, stop, provider, model, variant, share, command-palette, history, external-open, code-block copy, or tool-field copy controls in this slice.
- No visible promotion of share into transcript, composer chrome, or message footer surfaces before a later share-focused review.
- No breakpoint-driven composer mode system.
- No markdown/code line-height squeeze for visual density unless a future targeted test/review proves it is safe.
- No static transcript-shape collapse heuristics, no changes to deterministic work-boundary contracts, and no hiding of ambiguous transcript content.
- No shell/editor/browser/file-viewer expansion while doing verticality work.

## Implementation Packages

### Package 1: Whole-Control Spacing Resources
Status: complete.

Scope:
- Add resource keys for the touched root, toolbar, status/chip, transcript, row/detail, footer, diagnostics, markdown/code container, and composer spacing values.
- Replace hard-coded values in `OpenCodeControl.axaml` where the pass intentionally changes or stabilizes spacing.
- Keep resources independent from typography resources so future theme overrides can change fonts without hard overlap or clipping.
- Prefer reducing empty vertical gaps and redundant wrapper padding before changing line metrics.

Validation:
- Focused control tests compile and existing transcript rendering tests still pass.
- Manual or screenshot review should check desktop and narrow host widths for cramped or lopsided horizontal/vertical balance.

### Package 2: Remove Dead Density API
Status: complete.

Scope:
- Confirm `CompactMode` has no in-repo behavioral use or sample/test dependency.
- Remove the public property and backing field from `OpenCodeControl` if still unused.
- Update `docs/reference/control-contract.md` and any other current-truth docs that list `CompactMode` as a current input.
- Do not replace it with another density property.

Validation:
- Build proves no in-repo callers remain.
- Docs no longer imply a supported density-mode surface.

### Package 3: Message Footer Actions
Status: complete.

Scope:
- Replace the footer action `StackPanel` with a layout that supports footer-left diagnostics and footer-right actions.
- Align the action cluster to the bottom-right for all roles where feasible so shared actions behave consistently across user and assistant messages.
- Convert message-level `Copy` and latest-user-turn `Retry` to compact icon buttons using repo-owned vector/path icons.
- Preserve existing click handlers, command parameters, `MessageInvoked` behavior, retry routing, copy routing, and feature-toggle gating.
- Keep footer-level `Open` text-based and scoped to the existing primary-target rule.

Validation:
- Tests assert retry remains only on retryable user messages, copy remains available where the message exposes it, and the old `Copy text` behavior does not reappear.
- Tests assert accessible/automation names for icon-only copy/retry buttons.
- If visual-tree tests can reasonably inspect placement, assert action cluster alignment is consistent across user and assistant messages.

### Package 4: Diagnostics Footer Flyout
Status: complete.

Scope:
- Replace always-visible diagnostic chips with a compact footer-left diagnostics indicator when diagnostics are present and capability/toggle/settings allow them.
- The indicator should expose count or concise debug label text, not a large chip collection.
- Show details in a flyout that opens immediately on pointer hover and also opens through focus/click for keyboard and touch.
- Keep diagnostics as secondary information; normal operation must not depend on reading the flyout.

Validation:
- Tests assert diagnostics are hidden when capability/toggle/settings disable them.
- Tests assert a visible diagnostics indicator replaces visible diagnostic chip content when diagnostics are enabled.
- Tests assert the details remain reachable through non-hover interaction if the test framework can drive the flyout path.

### Package 5: Composer, Toolbar, And Chrome Tightening
Status: complete.

Scope:
- Tighten root padding, row spacing, toolbar padding, status/task/chip padding, composer outer padding, suggestion/palette card padding, attachment chip rhythm, and context-size spacing through resources.
- Preserve existing control behavior for pending approvals/questions, command palette, composer suggestions, runtime slash commands, shell commands, provider/model/variant/agent selectors, attachments, send/stop, and context-size display.
- Keep active tool chips active-only and compact. Do not move verbose completed/error tool details into toolbar chrome.
- Keep the composer recognizably rounded and modern; do not collapse it into a terminal prompt line.

Validation:
- Existing composer, command palette, approval/question, attachment, and selector tests should pass.
- Manual or screenshot review should verify the control still reads as a modern reusable control at desktop and narrow widths.

### Package 6: Markdown/Code Safety And Typography Resourcing
Status: complete.

Scope:
- Keep the current system-compatible font-family direction. Do not add a required custom font dependency.
- Centralize type/line metric values only where it improves maintainability.
- Do not reduce markdown paragraph, heading, label, or code token line heights unless a targeted clipping review proves safety.
- Preserve fenced-code scrollbar gutter behavior.

Validation:
- Run focused markdown/code rendering tests and relevant `Risk=TranscriptRendering` controls tests if markdown/code resources change.
- Inspect representative paragraphs, headings, lists, quotes, and fenced code blocks for clipping and scrollbar overlap.

### Package 7: Docs And Validation
Status: complete after final validation.

Scope:
- Update `docs/reference/control-contract.md` if `CompactMode` is removed or any current input/action wording changes.
- Update `docs/architecture/current-state.md` after implementation to record the final verticality truth.
- Keep this plan as the implementation record by marking packages complete and recording validation results.

Validation:
- Run `dotnet build OpenCodeAvalonia.sln`.
- Run `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"`.
- Run relevant slow controls risk groups when touched: `Risk=TranscriptRendering`, `Risk=TranscriptScroll`, and `Risk=ControlRichSurface`.
- Rerun any tests that fail during the session by exact test name after fixes.

## Acceptance Criteria For Future Implementation
- The default control remains compact without exposing a density selector.
- `CompactMode` is removed if it remains unused and behaviorless, and docs no longer list it as a supported current input.
- Whole-control spacing resources exist for touched root, toolbar, transcript, footer, diagnostic, detail, and composer surfaces.
- Collapsible transcript spaces remain the primary content-level way vertical footprint varies.
- Existing deterministic non-compaction and compaction-bearing work-span projection behavior is preserved.
- Message footer `Copy` and latest-user-turn `Retry` actions are compact icon buttons, bottom-right aligned consistently across roles where feasible, and accessible by keyboard and assistive tooling.
- Footer-level `Open` stays text-based, scoped, and not more prominent than before.
- Message diagnostics, when enabled and present, are discoverable through a compact footer-left flyout indicator with immediate hover reveal and non-hover access instead of always taking vertical chip rows.
- Typography remains system-compatible, theme-overridable, and does not depend on unavailable custom fonts.
- Markdown and code text do not clip after spacing or typography resource changes.
- Root, toolbar, transcript, and composer chrome are visibly tighter without becoming cramped, lopsided, or terminal-only.

## Validation Results
- `dotnet build OpenCodeAvalonia.sln`: passed.
- Focused control footer/flyout tests: passed.
- `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"`: passed.
- `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "Risk=TranscriptRendering|Risk=TranscriptScroll|Risk=ControlRichSurface"`: passed.
- During validation, `Risk=TranscriptScroll` initially reported a teardown `NullReferenceException` after `TranscriptAutoFollowSurvivesBurstyTailResizeUpdates`; exact rerun of that failed test passed, a full rerun of `Risk=TranscriptScroll` passed, and the final combined touched-risk command passed.

## Confidence State
- Implementation confidence is 100 percent for the next verticality slice under the decisions above.
- No open user questions remain before implementation.
- Implementation should still use normal engineering judgment and visual review for exact pixel values, icon paths, and flyout mechanics, but those are execution details rather than product-direction blockers.
