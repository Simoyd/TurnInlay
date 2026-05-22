# Avalonia MCP RC/Main Hardening Plan

Date: 2026-05-21

Status: Active RC/main planning record

## Context

The user requested a deep Avalonia-focused audit using five read-only `investigate` lanes and Avalonia MCP guidance to identify what the repo would likely do differently if the MCP rules had been available earlier.

This plan records the RC/main subset from that audit. Advanced theming, lookless-control, power-user customization, and broad future validation items are split to `plans/2026-05-21-avalonia-advanced-theming-power-user-plan.md`.

## Audit Evidence Used

- Five read-only xhigh investigation lanes covered setup/configuration, AXAML/styles, MVVM/lifetimes, custom control/property/API design, and samples/UX.
- Avalonia MCP guidance consulted included expert rules, compiled binding docs, custom control/property docs, styling docs, responsive layout docs, threading docs, diagnostics/deprecation guidance, and accessibility docs.
- No build, restore, test, UI launch, or package validation was run during the audit because the original audit was read-only.
- Avalonia DevTools support is explicitly out of scope for this repo by decision `docs/decisions/2026-05-21-no-avalonia-devtools-support.md`; do not add `AvaloniaUI.DiagnosticsSupport`, `AvaloniaUI.DeveloperTools`, `.WithDeveloperTools()`, `AttachDeveloperTools()`, legacy `Avalonia.Diagnostics`, or `AttachDevTools()` as part of this improvement sequence.

## Split Review Input

| Lane | Task id | Lens | Result used |
| --- | --- | --- | --- |
| RC scope review | `session-id-0835` | RC scope and release-prioritization classification | Recommended package alignment, host-slot isolation, UI-thread dispatch hardening, scoped property classification, and control-only compiled binding work as RC/main; moved project-wide binding defaults, broad theming, fonts, and lookless conversion to future; kept DevTools rejected. |
| Advanced theming review | `session-id-0834` | Lookless/templated control feasibility and theming architecture | Recommended keeping `OpenCodeControl` as a `UserControl` for RC, preserving current host slots, and moving lookless/control-theme, stable resource-key promises, fonts, and full host customization promises to an advanced plan. |
| Product boundary review | `session-id-0833` | Product versus sample ownership | Recommended `src/` for product hardening, sample-local handling for Zellij polish, and future scope for templated-control redesign, command/config UI, diagnostics adapters, and host-owned command/policy work. |
| Validation sequence review | `session-id-0832` | Validation burden and sequencing risk | Recommended quick RC polish first, then tested product hardening slices, visual/sample polish only with honest scope, and advanced/future for broad architecture or manual-proof-heavy work. |

## RC/Main Implementation Order

1. **Quick high-confidence fixes**
   - Align Avalonia package family versions, especially `Avalonia.Controls.ItemsRepeater` with the repo's other Avalonia `12.0.1` references.
   - Make Zellij workspace path comparison platform-aware so Linux paths remain case-sensitive.
   - Replace remaining sample workspace picker `.Path.LocalPath` usage with `TryGetLocalPath()` where the storage item may not map cleanly to a local file path.
   - Cache static brushes in hot product converters/custom rendering paths instead of repeatedly calling `Brush.Parse(...)`; sample brush cleanup can ride along when touching sample code.
   - Cancel `HoldToCloseButton` active holds when detached from the visual tree or when focus is lost. This is sample-local polish and should not displace product hardening.

2. **Product binding hardening: control-scoped typed and compiled bindings**
   - Start with `src/OpenCodeAvalonia.Controls/OpenCodeControl.axaml` rather than flipping project-wide defaults immediately.
   - Add root and template-level `x:DataType` declarations for stable view-model and item-template scopes.
   - Convert WPF-style ancestor bindings to Avalonia-friendly `$parent[...]` or named-element binding syntax where needed.
   - Keep genuinely dynamic or polymorphic cases as explicit `ReflectionBinding` with narrow justification.
   - Do not enable project-wide `AvaloniaUseCompiledBindingsByDefault` in this RC/main slice; that belongs to the advanced/future plan after the control-scoped migration proves out.

3. **Host-slot style isolation**
   - Scope broad `OpenCodeControl.Styles.axaml` selectors so host-provided `HeaderContent`, `ToolbarContent`, and `ToolbarDetailContent` are not accidentally restyled as internal control chrome.
   - Prefer classes or named internal containers for control-owned elements.
   - Add a regression test with host-supplied slot content.
   - Document any intentional inheritance if slot content should adopt the control visual system.

4. **Control property-system alignment**
   - Keep runtime/session/lifecycle inputs as direct properties where field-backed behavior and side effects matter.
   - For RC, classify visual/defaultable public inputs such as `PlaceholderText`, `HeaderTitle`, and host content slots; convert only if a concrete RC styling/defaulting need justifies public behavior churn.
   - Keep full `StyledProperty` audit and stable theming API promises in the advanced/future plan.
   - Update API tests and `docs/reference/control-contract.md` if public property behavior changes.

5. **UI-thread dispatch and event delivery hardening**
   - Replace blocking `Dispatcher.UIThread.InvokeAsync(...).GetAwaiter().GetResult()` paths where event/error delivery can be asynchronous or fire-and-forget.
   - Prefer `Post` for non-result UI event delivery and awaited `InvokeAsync` where a result is actually required.
   - Prefer the owning control dispatcher where practical for reusable control/library code.
   - Preserve documented event semantics that public control events are raised on the Avalonia UI thread.

6. **Accessibility semantics for custom interactive surfaces**
   - Convert the startup overlay's button-like panel into a real styled `Button`, or otherwise expose standard button automation semantics deliberately.
   - Improve expandable transcript detail semantics only when cheap and local, for example with `ToggleButton`/`Expander` semantics or expanded-state automation metadata.
   - Preserve existing strong `AutomationProperties.Name` coverage and add tests for changed semantics.

7. **Narrow resource hygiene on touched UI**
   - Use `DynamicResource` for values expected to change at runtime, especially theme-aware brushes.
   - Use `StaticResource` for fixed metrics where runtime retheming is not expected.
   - Do not make broad stable theming-resource or font promises in this RC/main plan.

8. **Sample-local responsive layout and UX polish when cheap**
   - Add overflow/scroll handling for dynamic Zellij workspace headers.
   - Restore keyboard focus after Zellij workspace and stacked-pane rerenders.
   - Wrap sample dialog bodies in `ScrollViewer` where runtime/user content can grow, and allow resizing where appropriate.
   - Keep `GridSplitter`/resizable-shell work out of RC unless the layout is already being touched and the behavior remains sample-local.
   - Do not let sample UX polish block product hardening, WU7/WU10, WU9, WU8, WU11, or packaging evidence.

## Moved To Advanced/Power-User Plan

- Lookless/templated-control feasibility and any `UserControl` to `TemplatedControl` migration.
- Project-wide compiled bindings by default after control-scoped migration is proven.
- Full `StyledProperty` audit and stable host theming API promises.
- Stable resource-key taxonomy, hard-coded color/font inventory, density tokens, light/high-contrast theme strategy, and packaged font strategy.
- System-theme adaptive sample strategy beyond local dark-first proof behavior.
- Formal accessibility/Appium validation posture.
- Resizable shell/GridSplitter behavior as a richer host-shell/sample feature rather than quick proof polish.
- Any MCP diagnostics adapter, command configuration UI, command template expansion, side-effect preview, host command/provider policy, or other host-owned power-user workflow.

## High-Impact Coverage Check

The high-impact audit themes are all represented above:

- Typed/compiled binding migration: item 2.
- Host-slot style isolation: item 3.
- Visual/defaultable property-system alignment: item 4, narrowed for RC to classification and only justified conversions.
- Non-blocking UI-thread dispatch/event delivery hardening: item 5.
- Accessibility semantics for custom interactive surfaces: item 6.

Items in the implementation order that were not in the high-impact list are included because they are low-risk quick wins, sample-local polish, or medium-priority cleanup discovered during the audit. Advanced/power-user work is no longer part of this RC/main plan.

## Validation Expectations By Work Type

- Docs-only plan updates: `git diff --check` and conflict-marker scan are sufficient; product tests are not applicable.
- Product AXAML/property/threading changes: run targeted headless control tests first, then `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` unless blocked.
- Sample-only Zellij/DebugHost changes: run matching sample-host headless tests plus the fast suite when practical.

## Flat Done Ledger

| Date | Item | Evidence | Status |
| --- | --- | --- | --- |
| 2026-05-21 | Completed five-lane read-only Avalonia audit and MCP synthesis | Conversation audit report and subagent reports | Done |
| 2026-05-21 | Created durable implementation-order plan | This file | Done |
| 2026-05-21 | Removed Avalonia DevTools support from the implementation sequence and locked the repo decision out | `docs/decisions/2026-05-21-no-avalonia-devtools-support.md` | Done |
| 2026-05-21 | Split advanced/power-user Avalonia items into a separate future plan | `plans/2026-05-21-avalonia-advanced-theming-power-user-plan.md` | Done |

## Manual Blocker And Bypass Ledger

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| None | None | None | None | None | Not needed | Clear | Continue |

## Defaults For Later Implementation

- Samples stay dark-first/local for RC unless a specific sample task promotes theme-adaptive behavior.
- Host slot content should be isolated from internal broad control styles by default; document any intentional inheritance.
- `PlaceholderText` and `HeaderTitle` stay direct properties unless a concrete RC style/defaulting need justifies conversion; full property/style API design belongs to the advanced plan.
