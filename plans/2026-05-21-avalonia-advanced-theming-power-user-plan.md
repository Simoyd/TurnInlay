# Avalonia Advanced Theming And Power-User Plan

Date: 2026-05-21

Status: Future/advanced planning record

## Context

This plan captures the Avalonia MCP audit items that should not ride the first-RC/main hardening path. It is for public customization contracts, broad architecture changes, power-user host customization, broader validation posture, and niche adapter work.

Baseline framework quality standards are not deferred here. The RC/main plan owns typed/compiled binding posture, property-system classification, resource hygiene/inventory, no-new-broad-style-leak expectations, and baseline accessibility semantics even when individual rollout steps are gated.

The RC/main subset remains in `plans/2026-05-21-avalonia-mcp-audit-improvement-plan.md`.

Avalonia DevTools support is not deferred here; it is rejected by `docs/decisions/2026-05-21-no-avalonia-devtools-support.md`.

## Review Input

| Lane | Task id | Lens | Result used |
| --- | --- | --- | --- |
| RC scope review | `session-id-0835` | RC scope and release-prioritization classification | Moved broad theming, fonts, and lookless conversion out of RC; later user review promoted baseline framework standards back to the RC/main plan. DevTools stays rejected. |
| Advanced theming review | `session-id-0834` | Lookless/templated control feasibility and theming architecture | Recommended a future lookless/control-theme feasibility spike, stable public resource policy, font tokens, and a host customization promise document. |
| Product boundary review | `session-id-0833` | Product versus sample ownership | Kept templated-control redesign, command/config UI, diagnostics adapters, and host policy work out of first-RC product scope. |
| Validation sequence review | `session-id-0832` | Validation burden and sequencing risk | Classified broad architecture/manual-proof-heavy work as advanced/future. |

## Advanced/Future Work Items

1. **Lookless/templated-control feasibility**
   - Evaluate whether `OpenCodeControl` should ever move from `UserControl` to `TemplatedControl`/lookless architecture.
   - Identify the minimum viable template-part contract, `ControlTheme` surface, and migration cost before any implementation.
   - Prefer extracting smaller styleable sub-controls before considering a whole-control conversion.
   - Record a separate design decision before any public templating contract is promised.

2. **Stable theming and customization contract**
   - Define which resource keys, style classes, pseudo-classes, and feature toggles are supported host customization surface.
   - Distinguish stable/public theming hooks from internal implementation resources.
   - Use the baseline inventory from the RC/main plan as input before promising stable public resource keys.
   - Keep host slot content host-styled by default unless an explicit promoted customization contract changes the rule and tests the new behavior.

3. **Public property/style API expansion after baseline audit**
   - Use the RC/main property-system audit as input before promising host-facing style/default behavior.
   - Promote additional `StyledProperty` conversions only where a stable public customization need exists.
   - Treat any conversion as public API behavior work requiring tests and `docs/reference/control-contract.md` updates.

4. **Theme variants, fonts, and density system**
   - Decide whether samples and product resources should support system-theme adaptation, dark-only behavior, high-contrast variants, or explicit theme variants.
   - Replace hard-coded font family strings with overrideable font resources if cross-platform visual consistency becomes a release requirement.
   - Define density tokens for compact/default/comfortable modes only after a host need is promoted.

5. **Advanced validation and accessibility posture**
   - Add formal accessibility validation and/or Appium coverage only when a release/platform claim requires it.
   - Keep obvious accessibility fixes in the RC/main plan when touching UI, but reserve cross-platform assistive-tech evidence for a future validation program.
   - Expand UI snapshot/vision targets only as write-mode validation tooling, not product API.

6. **Richer sample-host and shell customization features**
   - Treat resizable panes, full `GridSplitter` behavior, richer layout personalization, theme switching, and shell-level navigation as sample/host-owned unless a reusable control gap is proven.
   - Do not promote sample-host convenience into `src/` without a reusable product contract need.
   - Preserve the rejection of `SampleOrchestration` and embedded editor/browser/viewer/terminal surfaces.

7. **MCP, command, and diagnostics adapter futures**
   - Product polish can use existing runtime command metadata when already in RC scope.
   - New MCP diagnostics adapters, command configuration UI, command template expansion, side-effect previews, host command/provider policy, organization policy, and provider/account UX remain host-owned or future unless explicitly promoted.
   - Do not add Avalonia DevTools support as part of any diagnostics plan.

## Out Of Scope And Rejected

- Avalonia DevTools support, `AvaloniaUI.DiagnosticsSupport`, `AvaloniaUI.DeveloperTools`, `.WithDeveloperTools()`, `AttachDeveloperTools()`, legacy `Avalonia.Diagnostics`, or `AttachDevTools()` tooling.
- A full OpenCode Desktop shell clone.
- `SampleOrchestration` or equivalent shared sample orchestration engine.
- OpenCodeAvalonia-owned credential storage, auth policy, provider policy, app settings, or organization policy.
- Embedded PTY terminal, editor, browser, or file viewer inside `OpenCodeControl` or bundled sample hosts.

## Promotion Gate

Before any item in this plan becomes implementation scope, record the concrete host/product need and decide whether it belongs in `src/`, `samples/`, docs/playbooks, or downstream host code. Use `docs/playbooks/future-consideration-promotion-gate.md` when classification is uncertain.

Do not use this plan to postpone baseline framework standards already owned by the RC/main plan. If a task is about making product/control code meet the repo's default Avalonia quality bar, route it through `plans/2026-05-21-avalonia-mcp-audit-improvement-plan.md` instead.

## Validation Expectations When Promoted

- Lookless/control-theme work: API tests, control headless tests, snapshot/visual proof where available, and updated public contract docs.
- Stable theming resources: tests or snapshots proving default visual behavior, plus documented host override surface.
- Advanced accessibility: explicit platform/manual QA checkpoints when user/operator evidence is required.
- Sample-shell customization: matching sample-host headless tests and honest manual/visual proof status.

## Flat Done Ledger

| Date | Item | Evidence | Status |
| --- | --- | --- | --- |
| 2026-05-21 | Split advanced/power-user Avalonia items out of the RC/main plan | This file and `plans/2026-05-21-avalonia-mcp-audit-improvement-plan.md` | Done |
| 2026-05-21 | Moved baseline framework standards back to the RC/main plan and narrowed this plan to public customization/broad architecture work | This file and `plans/2026-05-21-avalonia-mcp-audit-improvement-plan.md` | Done |

## Manual Blocker And Bypass Ledger

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| None | None | None | None | None | Not needed | Clear | Continue |
