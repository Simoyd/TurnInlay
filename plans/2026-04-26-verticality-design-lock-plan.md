# Verticality Design Lock Plan

Date: 2026-04-26

## Status
- Status: planning lock, not implemented in this slice
- Owner: current OpenCodeAvalonia task thread
- Branch: `ai/verticality-decisions`
- Worktree: `C:\Users\operator\source\repos\worktrees\OpenCodeAvalonia-verticality-decisions`
- Deliverable: durable verticality decisions after the tight transcript density investigation, with implementation-ready follow-up scope and explicit non-goals
- Verification: docs-only planning update; no product validation required until implementation work starts

## Context
- The tight transcript/tool density pass implemented low-risk compact transcript work and recorded several broader verticality ideas as investigated but not approved.
- The follow-up direction rejects modes and hidden affordances in favor of one compact, usable default control experience.
- The only expected variable density behavior should come from collapsible transcript content inside the main scrollable area, especially work spans, tools, compaction markers, and future message-group collapse surfaces.
- The control should remain minimal, beautiful, and modern without becoming a terminal transcript or requiring a host shell to make it usable.

## Locked Decisions
- Global density modes are declined. Do not add compact/comfortable mode switches as a product feature unless a future user decision reopens this.
- The default control presentation should be compact by design. Compactness is the baseline, not an opt-in mode.
- Whole-control spacing tokenization is accepted as a useful underlying implementation direction. It should support the default compact presentation, not expose a mode system by default.
- Broad typography work is allowed only as a compatibility-safe refinement. The implementation should use common system-compatible UI typography and avoid custom or exotic fonts that make the control unreliable across machines.
- Hover-reveal action footers are declined. Important message actions should remain discoverable and keyboard/touch accessible rather than hidden until hover.
- Icon-only treatment is approved only for narrow message footer actions such as copy and retry, with accessible names/tooltips and consistent bottom-right placement. Other icon-only conversions need explicit review before implementation.
- Diagnostics may move from always-visible chips into a progressive debug affordance because they are secondary/debug information, not core message actions. The preferred shape is a left-side message-footer diagnostic indicator that reveals diagnostic details immediately on hover and also supports focus/click for keyboard and touch access.
- Responsive composer modes are declined. Do not add alternate composer modes or breakpoint-driven product behavior as a default feature.
- Aggressive markdown/code line-height tightening remains declined. Preserve explicit line metrics and avoid changes that risk clipping markdown, fenced code, or syntax-highlighted token text.
- Typography must remain theme-compatible and dynamic. Spacing tokenization may provide sane compact defaults, but it must not lock typography into fixed metrics that prevent advanced theming or host-side style overrides later.
- Icon vocabulary can be implementation-owned for the first pass. Use simple, recognizable, repo-owned vector icons and allow later visual adjustment without changing the contract.

## Implementation-Ready Follow-Up
- Add or consolidate compact spacing resource keys for touched control surfaces, starting with transcript group gaps, child-block margins, message footer spacing, tool row rhythm, compaction separator rhythm, composer padding, and local chrome gutters.
- Keep the tokenization incremental: migrate surfaces as they are touched, and avoid a broad style rewrite that changes behavior without visible review.
- Align message footer actions to the bottom-right consistently across user and assistant message groups where the rail/group layout allows it.
- Convert approved message footer actions such as copy and latest-user-turn retry from word buttons to compact icon buttons while preserving accessible names, tooltips, focus visuals, and automation identities.
- Replace always-visible diagnostic chips with a compact footer-left diagnostic indicator/popover when diagnostics are present. The popover should appear without a delayed hover timer, should not be required for normal operation, and must have a non-hover path.
- Use vector/path icons or a repo-owned icon approach rather than relying on fragile icon fonts. The visual choice can be made by implementation review as long as it stays simple and recognizable.
- Refine typography only through common system/default font usage, consistent type scale resources, readable metadata hierarchy, and safe line metrics. Do not introduce a branded font dependency or font download, and do not couple text sizes to spacing tokens in a way that makes future theme overrides brittle.
- Preserve markdown/code safety as a hard constraint: any typography or spacing change touching markdown/code blocks must prove that text is not vertically clipped and that fenced-code scrollbars still reserve readable space.

## Current Action Inventory
- Message footer actions currently include `Retry`, `Copy`, and conditional `Open` buttons when `OpenCodeFeatureToggles.ShowMessageActions` is enabled.
- `Retry` appears only for user messages whose `AvailableActions` include retry. It is not an assistant-message action today.
- `Copy` appears when the message exposes copy availability. Code blocks and tool input/output/error fields also have narrower scoped copy buttons separate from the whole-message footer.
- `Open` footer behavior is separate from inline link/file open buttons. Inline markdown links or file targets can render as visible buttons inside the message content, and multiple content-level open buttons can appear when the message has multiple links. The footer `Open` button appears only when the renderer can resolve exactly one primary external target for the whole message.
- Diagnostics currently render as compact diagnostic chips when diagnostics are present and both runtime capability and `ShowDiagnostics` allow them. The next preferred design is to move that debug information behind a compact footer-left indicator with instant hover/focus/click reveal.
- Share is not a message footer action and does not live inside a message bubble. It is a session-level runtime action available through `/share` composer command handling or the control command palette (`Ctrl+P` or the `Commands` button) when the active runtime advertises the action. Running it asks for confirmation before first publish, then calls the runtime share endpoint and copies the returned URL; if a share URL already exists, running share copies the existing URL without republishing.
- Runtime actions such as compact, undo, redo, fork, share, and unshare should remain command-palette/slash-command actions unless a later design explicitly promotes one into visible chrome.
- `Open` and `Share` nuance is intentionally deferred to later targeted cleanup/testing. The next verticality implementation should use best judgment to avoid making either more prominent or risky; do not block copy/retry icon work or diagnostics disclosure on fully redesigning open/share behavior.

## Explicit Non-Goals
- No host-facing density mode API as part of the current direction.
- No compact/comfortable toggle in the reusable control or sample host.
- No hover-only access to core message actions.
- No icon-only composer, approval, question, send, stop, provider, model, variant, share, command-palette, or history controls without a separate decision.
- No conversion of share, runtime actions, tool-field copy buttons, code-block copy buttons, or external-open affordances into the initial message-footer icon scope unless implementation review finds a very narrow obvious case. Diagnostics are allowed as a footer-left debug disclosure, not as a right-side action icon.
- No visible promotion of share into transcript, composer chrome, or message footer surfaces before a later share-focused review.
- No breakpoint-driven composer mode system.
- No markdown/code line-height squeeze for visual density unless a future targeted test/review proves it is safe.
- No shell/editor/browser/file-viewer expansion while doing verticality work.

## Feedback And Decision Surface
- The main unresolved design choice is icon vocabulary, not whether message footer icons should exist. A safe default is vector icons for copy and retry with tooltips and accessible names; explicit user input is only needed if a specific visual style is desired. The initial implementation can choose the icons and leave visual tuning for later.
- Typography does not need a subjective font decision unless a branded appearance is desired. The safer default is system-native UI fonts for prose and a conventional monospace fallback stack for code, with sizes and weights tuned through resources.
- Spacing tokenization is worthwhile because it makes compactness maintainable, but it should not be allowed to become a mode architecture. Name tokens around control structure and role, not around user-selectable density states.
- Spacing tokens should be independent from type tokens. Compact spacing can assume the default type scale, but the control must still survive larger/smaller themed fonts without clipping or hard overlap.
- Declining responsive modes means narrow-width behavior still needs basic robustness, but not alternate product modes. The implementation should wrap, compress, or overflow gracefully rather than switching the composer into a different conceptual layout.
- Declining hover-reveal footers does not prevent subtle hover/focus styling. It only prevents hiding important actions until hover.
- The diagnostics hover/focus popover is not a reversal of the hover-footer decision because diagnostics are non-essential debug metadata. It still needs keyboard/touch access so it does not become mouse-only information.
- The remaining high-value verticality work is mostly inside the scrollable transcript: more reliable collapse facts, better collapsed rows, compact message footers, and spacing resources that prevent future regressions.

## Acceptance Criteria For Future Implementation
- The default control remains compact without exposing a density selector.
- Collapsible transcript spaces remain the primary way vertical footprint varies.
- Message footer copy/retry actions are compact icon buttons, bottom-right aligned where feasible, and accessible by keyboard and assistive tooling.
- Message diagnostics, when enabled and present, are discoverable through a compact footer-left indicator with immediate reveal and non-hover access instead of always taking vertical space as chips.
- Spacing resource keys exist for the touched compact surfaces and reduce hard-coded spacing drift.
- Typography remains system-compatible, theme-overridable, and does not depend on unavailable custom fonts.
- Markdown and code text do not clip after any typography or spacing changes.
- Tests or focused visual assertions cover any changed action accessibility, footer placement behavior, and markdown/code line metrics where feasible.
