# Avalonia Advanced Theming And Power-User Plan

Date: 2026-05-21

Status: Future/advanced planning record

## Context

This plan captures the Avalonia MCP audit items that should not ride the first-RC/main hardening path. They are useful future directions for advanced theming, power-user host customization, broader validation posture, and niche adapter work, but they carry public API, architecture, visual QA, or host-boundary risk that is too high for RC polish.

The RC/main subset remains in `plans/2026-05-21-avalonia-mcp-audit-improvement-plan.md`.

Avalonia DevTools support is not deferred here; it is rejected by `docs/decisions/2026-05-21-no-avalonia-devtools-support.md`.

## Review Input

| Lane | Task id | Lens | Result used |
| --- | --- | --- | --- |
| RC scope review | `session-id-0835` | RC scope and release-prioritization classification | Moved project-wide compiled bindings, broad theming, fonts, and lookless conversion out of RC; kept DevTools rejected. |
| Advanced theming review | `session-id-0834` | Lookless/templated control feasibility and theming architecture | Recommended a future lookless/control-theme feasibility spike, stable resource policy, font tokens, and a host customization promise document. |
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
   - Decide whether host slot content should inherit control styling or remain host-styled, then document the rule and test it.
   - Add a hard-coded color, brush, font, spacing, and density inventory before making stronger theming claims.

3. **Full property-system audit for styleable inputs**
   - Audit `OpenCodeControl` public inputs for `StyledProperty` candidates only where style/default values are real host needs.
   - Keep runtime/session/lifecycle inputs direct unless a concrete style/binding requirement proves otherwise.
   - Treat any conversion as public API behavior work requiring tests and `docs/reference/control-contract.md` updates.

4. **Project-wide compiled binding posture**
   - Consider `AvaloniaUseCompiledBindingsByDefault` only after the control-scoped typed binding migration is stable.
   - Inventory remaining dynamic/polymorphic templates and explicitly mark unavoidable reflection bindings.
   - Treat this as a trimming/AOT posture improvement, not an RC blocker.

5. **Theme variants, fonts, and density system**
   - Decide whether samples and product resources should support system-theme adaptation, dark-only behavior, high-contrast variants, or explicit theme variants.
   - Replace hard-coded font family strings with overrideable font resources if cross-platform visual consistency becomes a release requirement.
   - Define density tokens for compact/default/comfortable modes only after a host need is promoted.

6. **Advanced validation and accessibility posture**
   - Add formal accessibility validation and/or Appium coverage only when a release/platform claim requires it.
   - Keep obvious accessibility fixes in the RC/main plan when touching UI, but reserve cross-platform assistive-tech evidence for a future validation program.
   - Expand UI snapshot/vision targets only as write-mode validation tooling, not product API.

7. **Richer sample-host and shell customization features**
   - Treat resizable panes, full `GridSplitter` behavior, richer layout personalization, theme switching, and shell-level navigation as sample/host-owned unless a reusable control gap is proven.
   - Do not promote sample-host convenience into `src/` without a reusable product contract need.
   - Preserve the rejection of `SampleOrchestration` and embedded editor/browser/viewer/terminal surfaces.

8. **MCP, command, and diagnostics adapter futures**
   - Product polish can use existing runtime command metadata when already in RC scope.
   - New MCP diagnostics adapters, command configuration UI, command template expansion, side-effect previews, host command/provider policy, organization policy, and provider/account UX remain host-owned or future unless explicitly promoted.
   - Do not add Avalonia DevTools support as part of any diagnostics plan.

## Out Of Scope And Rejected

- Avalonia DevTools support, `AvaloniaUI.DiagnosticsSupport`, `AvaloniaUI.DeveloperTools`, `.WithDeveloperTools()`, `AttachDeveloperTools()`, legacy `Avalonia.Diagnostics`, or `AttachDevTools()` tooling.
- A full OpenCode Desktop shell clone.
- `SampleOrchestration` or equivalent shared sample orchestration engine.
- OpenCodeAvalonia-owned credential storage, auth policy, provider policy, app settings, or organization policy.
- Embedded PTY terminal, editor, browser, or file viewer inside `OpenCodeControl`.

## Promotion Gate

Before any item in this plan becomes implementation scope, record the concrete host/product need and decide whether it belongs in `src/`, `samples/`, docs/playbooks, or downstream host code. Use `docs/playbooks/future-consideration-promotion-gate.md` when classification is uncertain.

## Validation Expectations When Promoted

- Lookless/control-theme work: API tests, control headless tests, snapshot/visual proof where available, and updated public contract docs.
- Stable theming resources: tests or snapshots proving default visual behavior, plus documented host override surface.
- Project-wide compiled bindings: build proof and targeted binding/control tests before broader fast suite.
- Advanced accessibility: explicit platform/manual QA checkpoints when user/operator evidence is required.
- Sample-shell customization: matching sample-host headless tests and honest manual/visual proof status.

## Flat Done Ledger

| Date | Item | Evidence | Status |
| --- | --- | --- | --- |
| 2026-05-21 | Split advanced/power-user Avalonia items out of the RC/main plan | This file and `plans/2026-05-21-avalonia-mcp-audit-improvement-plan.md` | Done |

## Manual Blocker And Bypass Ledger

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| None | None | None | None | None | Not needed | Clear | Continue |
