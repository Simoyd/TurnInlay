# Avalonia MCP RC/Main Hardening Plan

Date: 2026-05-21

Status: Active RC/main planning record

## Context

The user requested a deep Avalonia-focused audit using five read-only `investigate` lanes and Avalonia MCP guidance to identify what the repo would likely do differently if the MCP rules had been available earlier.

This plan records the RC/main subset from that audit. Baseline framework quality standards stay here even when rollout is gated. Public customization contracts, lookless-control architecture, power-user features, and broad future validation items are split to `plans/2026-05-21-avalonia-advanced-theming-power-user-plan.md`.

## Audit Evidence Used

- Five read-only xhigh investigation lanes covered setup/configuration, AXAML/styles, MVVM/lifetimes, custom control/property/API design, and samples/UX.
- Avalonia MCP guidance consulted included expert rules, compiled binding docs, custom control/property docs, styling docs, responsive layout docs, threading docs, diagnostics/deprecation guidance, and accessibility docs.
- No build, restore, test, UI launch, or package validation was run during the audit because the original audit was read-only.
- Avalonia DevTools support is explicitly out of scope for this repo by decision `docs/decisions/2026-05-21-no-avalonia-devtools-support.md`; do not add `AvaloniaUI.DiagnosticsSupport`, `AvaloniaUI.DeveloperTools`, `.WithDeveloperTools()`, `AttachDeveloperTools()`, legacy `Avalonia.Diagnostics`, or `AttachDevTools()` as part of this improvement sequence.

## Split Review Input

| Lane | Task id | Lens | Result used |
| --- | --- | --- | --- |
| RC scope review | `session-id-0835` | RC scope and release-prioritization classification | Recommended package alignment, host-slot isolation, UI-thread dispatch hardening, scoped property classification, and control-only compiled binding work as RC/main; later user review promoted baseline framework standards and audits here while keeping ungated broad architecture flips out; kept DevTools rejected. |
| Advanced theming review | `session-id-0834` | Lookless/templated control feasibility and theming architecture | Recommended keeping `OpenCodeControl` as a `UserControl` for RC, preserving current host slots, and moving lookless/control-theme, stable resource-key promises, fonts, and full host customization promises to an advanced plan. Baseline resource inventory remains main-plan framework hygiene. |
| Product boundary review | `session-id-0833` | Product versus sample ownership | Recommended `src/` for product hardening, sample-local handling for Zellij polish, and future scope for templated-control redesign, command/config UI, diagnostics adapters, and host-owned command/policy work. |
| Validation sequence review | `session-id-0832` | Validation burden and sequencing risk | Recommended quick RC polish first, then tested product hardening slices, visual/sample polish only with honest scope, and advanced/future for broad architecture or manual-proof-heavy work. |

## 2026-05-23 Source-Update Max-Confidence Refresh

After merging latest `origin/dev`, four read-only `investigate` lanes rechecked this plan against the updated source/docs. The merged source updates were materially unrelated to Avalonia hardening: the notable new work is repo-local C# LSP broker tooling and workflow documentation. The implementation order remains valid, with only validation/tooling wording and the ItemsRepeater package-alignment caveat tightened here.

| Lane | Task id | Lens | Result used |
| --- | --- | --- | --- |
| Source update impact | `session-id-0820` | Merged `origin/dev` source/docs impact | Confirmed C# LSP broker work is non-product tooling and does not change Avalonia control hardening scope; recommended a write-mode-only LSP broker note and current validation-policy alignment. |
| Product Avalonia fit | `session-id-0819` | `src/OpenCodeAvalonia.Controls` implementation fit | Confirmed compiled-binding, host-slot style isolation, property-system, dispatcher, accessibility, and resource-hygiene items remain grounded; flagged package-alignment wording as unsafe unless package availability is verified during implementation. |
| Sample plan fit | `session-id-0818` | Zellij sample and product-boundary fit | Confirmed sample path handling, hold-to-close, and responsive polish remain sample-local quick fixes and should not be promoted into product shell or final Zellij parity scope. |
| Validation workflow fit | `session-id-0817` | Validation, ledgers, DevTools, and handoff | Confirmed DevTools rejection remains hard policy; recommended deferring docs/code validation wording to current playbooks and treating LSP broker as write-mode tooling only. |

Human-needed decisions from the refresh: none. True blockers from the refresh: none.

## RC/Main Implementation Order

1. **Quick high-confidence fixes**
   - Audit Avalonia package family versions. Verify whether an `Avalonia.Controls.ItemsRepeater` package matching the repo's other Avalonia `12.0.1` references exists before changing it; if it remains unavailable, keep and document the current `12.0.0` exception rather than treating it as drift.
   - Make Zellij workspace path comparison platform-aware so Linux paths remain case-sensitive.
   - Replace remaining sample workspace picker `.Path.LocalPath` usage with `TryGetLocalPath()` where the storage item may not map cleanly to a local file path.
   - Cache static brushes in hot product converters/custom rendering paths instead of repeatedly calling `Brush.Parse(...)`; sample brush cleanup can ride along when touching sample code.
   - Cancel `HoldToCloseButton` active holds when detached from the visual tree or when focus is lost. This is sample-local polish and should not displace product hardening.

2. **Product binding standards: typed and compiled bindings**
   - Treat typed/compiled bindings as the product standard for new or touched product/control AXAML.
   - Start with `src/OpenCodeAvalonia.Controls/OpenCodeControl.axaml` rather than flipping project-wide defaults immediately.
   - Add root and template-level `x:DataType` declarations for stable view-model and item-template scopes.
   - Convert WPF-style ancestor bindings to Avalonia-friendly `$parent[...]` or named-element binding syntax where needed.
   - Inventory remaining dynamic or polymorphic cases and keep them as explicit `ReflectionBinding` with narrow justification.
   - After the control-scoped migration and exception inventory are stable, decide whether `AvaloniaUseCompiledBindingsByDefault` can be enabled as a gated framework-quality step. Do not flip it blindly before exceptions are known.

3. **Host-slot style isolation**
   - Scope broad `OpenCodeControl.Styles.axaml` selectors so host-provided `HeaderContent`, `ToolbarContent`, and `ToolbarDetailContent` are not accidentally restyled as internal control chrome.
   - Prefer classes or named internal containers for control-owned elements.
   - Make no-new-broad-style-leak a product coding standard for new control styles.
   - Add a regression test with host-supplied slot content.
   - Document any intentional inheritance if slot content should adopt the control visual system.

4. **Control property-system baseline audit and alignment**
   - Keep runtime/session/lifecycle inputs as direct properties where field-backed behavior and side effects matter.
   - Audit every public `OpenCodeControl` input and record the `DirectProperty` versus `StyledProperty` rationale as main framework quality work.
   - Convert visual/defaultable public inputs such as `PlaceholderText`, `HeaderTitle`, or host content slots only if a concrete styling/defaulting need justifies public behavior churn.
   - Keep stable theming API promises and broad public customization contracts in the advanced/future plan.
   - Update API tests and `docs/reference/control-contract.md` if public property behavior changes.

5. **UI-thread dispatch and event delivery hardening**
   - Replace blocking `Dispatcher.UIThread.InvokeAsync(...).GetAwaiter().GetResult()` paths where event/error delivery can be asynchronous or fire-and-forget.
   - Prefer `Post` for non-result UI event delivery and awaited `InvokeAsync` where a result is actually required.
   - Prefer the owning control dispatcher where practical for reusable control/library code.
   - Preserve documented event semantics that public control events are raised on the Avalonia UI thread.

6. **Accessibility semantics for custom interactive surfaces**
   - Set the baseline product standard that custom interactive surfaces use real Avalonia controls where practical, or explicit automation semantics where not.
   - Convert the startup overlay's button-like panel into a real styled `Button`, or otherwise expose standard button automation semantics deliberately.
   - Improve expandable transcript detail semantics only when cheap and local, for example with `ToggleButton`/`Expander` semantics or expanded-state automation metadata.
   - Preserve existing strong `AutomationProperties.Name` coverage and add tests for changed semantics.

7. **Baseline resource hygiene and inventory**
   - Inventory product hard-coded colors, brushes, fonts, spacing, and density-like metrics before making stronger theming claims.
   - Replace obvious product-level hard-coding with narrowly owned resources when touching the same UI.
   - Use `DynamicResource` for values expected to change at runtime, especially theme-aware brushes.
   - Use `StaticResource` for fixed metrics where runtime retheming is not expected.
   - Do not make broad stable theming-resource, density-mode, high-contrast, or packaged-font promises in this RC/main plan.

8. **Sample-local responsive layout and UX polish when cheap**
   - Add overflow/scroll handling for dynamic Zellij workspace headers.
   - Restore keyboard focus after Zellij workspace and stacked-pane rerenders.
   - Wrap sample dialog bodies in `ScrollViewer` where runtime/user content can grow, and allow resizing where appropriate.
   - Keep `GridSplitter`/resizable-shell work out of RC unless the layout is already being touched and the behavior remains sample-local.
   - Do not let sample UX polish block product hardening, WU7/WU10, WU9, WU8, WU11, or packaging evidence.

## Moved To Advanced/Power-User Plan

- Lookless/templated-control feasibility and any `UserControl` to `TemplatedControl` migration.
- Stable host theming API promises and public customization contracts beyond the baseline property audit.
- Stable resource-key taxonomy, density tokens, light/high-contrast theme strategy, and packaged font strategy beyond the baseline inventory/hygiene pass.
- System-theme adaptive sample strategy beyond local dark-first proof behavior.
- Formal accessibility/Appium validation posture.
- Resizable shell/GridSplitter behavior as a richer host-shell/sample feature rather than quick proof polish.
- Any MCP diagnostics adapter, command configuration UI, command template expansion, side-effect preview, host command/provider policy, or other host-owned power-user workflow.

## High-Impact Coverage Check

The high-impact audit themes are all represented above:

- Typed/compiled binding migration and project binding standard: item 2.
- Host-slot style isolation and no-new-broad-style-leak standard: item 3.
- Visual/defaultable property-system audit and alignment: item 4.
- Non-blocking UI-thread dispatch/event delivery hardening: item 5.
- Accessibility baseline semantics for custom interactive surfaces: item 6.
- Baseline resource inventory and hygiene: item 7.

Items in the implementation order that were not in the high-impact list are included because they are low-risk quick wins, sample-local polish, or medium-priority cleanup discovered during the audit. Advanced/power-user work is no longer part of this RC/main plan.

## Validation Expectations By Work Type

- Docs-only plan updates: follow `docs/playbooks/docs-maintenance.md`, including `git diff --check`, edited-doc conflict-marker scan, targeted stale-wording scans when relevant, and reviewed status/diff/stat; product tests are not applicable when product code, public contracts, build/test files, runtime behavior, and sidecar expectations are untouched.
- Product AXAML/property/threading changes: run targeted headless control tests first, build when appropriate, then `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` unless blocked, and run every matching `Risk=<area>` slow group or exact slow test when touched code can affect it.
- Sample-only Zellij/DebugHost changes: run matching sample-host headless tests, then `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` unless blocked; run matching slow risk groups or exact slow tests when the changed behavior touches a tagged risk area.
- C# LSP broker tooling is write-mode-only non-product tooling. Strict read-only review lanes must not run broker commands; if broker files are touched, use `docs/playbooks/csharp-lsp-broker.md` and record any mixed `csharp-ls` stderr evidence honestly.
- Interactive app/UI launches remain manual/operator-owned unless explicitly authorized for the exact launch; report them as `not run` or blocked on manual UI validation instead of launching samples by default.

## Flat Done Ledger

| Date | Item | Evidence | Status |
| --- | --- | --- | --- |
| 2026-05-21 | Completed five-lane read-only Avalonia audit and MCP synthesis | Conversation audit report and subagent reports | Done |
| 2026-05-21 | Created durable implementation-order plan | This file | Done |
| 2026-05-21 | Removed Avalonia DevTools support from the implementation sequence and locked the repo decision out | `docs/decisions/2026-05-21-no-avalonia-devtools-support.md` | Done |
| 2026-05-21 | Split advanced/power-user Avalonia items into a separate future plan | `plans/2026-05-21-avalonia-advanced-theming-power-user-plan.md` | Done |
| 2026-05-21 | Promoted baseline compiled-binding, property-system, resource-hygiene, style-leak, and accessibility standards back to RC/main scope | This file and user confirmation | Done |
| 2026-05-23 | Re-ran max-confidence review after latest `origin/dev` merge | Four read-only lanes `session-id-0820`, `session-id-0819`, `session-id-0818`, and `session-id-0817`; this refresh section | Done |

## Manual Blocker And Bypass Ledger

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| None | None | None | None | None | Not needed | Clear | Continue |

## Defaults For Later Implementation

- Samples stay dark-first/local for RC unless a specific sample task promotes theme-adaptive behavior.
- Host slot content should be isolated from internal broad control styles by default; document any intentional inheritance.
- `PlaceholderText` and `HeaderTitle` stay direct properties unless a concrete RC style/defaulting need justifies conversion; full public theme/customization contract design belongs to the advanced plan.
- `AvaloniaUseCompiledBindingsByDefault` is a gated main-plan framework-quality decision after control-scoped migration and exception inventory, not a power-user feature.
