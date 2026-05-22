# Avalonia MCP Audit Improvement Plan

Date: 2026-05-21

Status: Active planning record

## Context

The user requested a deep Avalonia-focused audit using five read-only `investigate` lanes and Avalonia MCP guidance to identify what the repo would likely do differently if the MCP rules had been available earlier.

This plan records the suggested implementation order from that audit. It is a planning and routing artifact only; it does not claim the underlying fixes are implemented.

## Audit Evidence Used

- Five read-only xhigh investigation lanes covered setup/configuration, AXAML/styles, MVVM/lifetimes, custom control/property/API design, and samples/UX.
- Avalonia MCP guidance consulted included expert rules, compiled binding docs, custom control/property docs, styling docs, responsive layout docs, threading docs, diagnostics/deprecation guidance, and accessibility docs.
- No build, restore, test, UI launch, or package validation was run during the audit because the original audit was read-only.
- Avalonia DevTools support is explicitly out of scope for this repo by decision `docs/decisions/2026-05-21-no-avalonia-devtools-support.md`; do not add `AvaloniaUI.DiagnosticsSupport`, `.WithDeveloperTools()`, `AttachDeveloperTools()`, or the `AvaloniaUI.DeveloperTools` tool as part of this improvement sequence.

## Implementation Order

1. **Quick high-confidence fixes**
   - Align Avalonia package family versions, especially `Avalonia.Controls.ItemsRepeater` with the repo's other Avalonia `12.0.1` references.
   - Make Zellij workspace path comparison platform-aware so Linux paths remain case-sensitive.
   - Replace remaining sample workspace picker `.Path.LocalPath` usage with `TryGetLocalPath()` where the storage item may not map cleanly to a local file path.
   - Cache static brushes in hot converters/custom rendering paths instead of repeatedly calling `Brush.Parse(...)`.
   - Cancel `HoldToCloseButton` active holds when detached from the visual tree or when focus is lost.

2. **Product binding hardening: typed and compiled bindings**
   - Start with `src/OpenCodeAvalonia.Controls/OpenCodeControl.axaml` rather than flipping project-wide defaults immediately.
   - Add root and template-level `x:DataType` declarations for stable view-model and item-template scopes.
   - Convert WPF-style ancestor bindings to Avalonia-friendly `$parent[...]` or named-element binding syntax where needed.
   - Keep genuinely dynamic or polymorphic cases as explicit `ReflectionBinding` with narrow justification.
   - After product control migration is stable, consider enabling `AvaloniaUseCompiledBindingsByDefault` for Avalonia projects.

3. **Host-slot style isolation**
   - Scope broad `OpenCodeControl.Styles.axaml` selectors so host-provided `HeaderContent`, `ToolbarContent`, and `ToolbarDetailContent` are not accidentally restyled as internal control chrome.
   - Prefer classes or named internal containers for control-owned elements.
   - Add a regression test with host-supplied slot content.
   - Document any intentional inheritance if slot content should adopt the control visual system.

4. **Control property-system alignment**
   - Keep runtime/session/lifecycle inputs as direct properties where field-backed behavior and side effects matter.
   - Revisit visual/defaultable public inputs such as `PlaceholderText`, `HeaderTitle`, and possibly host content slots as `StyledProperty` candidates.
   - Update API tests and `docs/reference/control-contract.md` if public property behavior changes.

5. **UI-thread dispatch and event delivery hardening**
   - Replace blocking `Dispatcher.UIThread.InvokeAsync(...).GetAwaiter().GetResult()` paths where event/error delivery can be asynchronous or fire-and-forget.
   - Prefer `Post` for non-result UI event delivery and awaited `InvokeAsync` where a result is actually required.
   - Prefer the owning control dispatcher where practical for reusable control/library code.
   - Preserve documented event semantics that public control events are raised on the Avalonia UI thread.

6. **Accessibility semantics for custom interactive surfaces**
   - Convert the startup overlay's button-like panel into a real styled `Button`, or otherwise expose standard button automation semantics deliberately.
   - Consider `ToggleButton` or `Expander` semantics for expandable transcript details, or expose expanded state through automation metadata.
   - Preserve existing strong `AutomationProperties.Name` coverage and add tests for changed semantics.

7. **Theming and resource policy pass**
   - Decide whether samples are intentionally dark-only or should follow the system theme via `FluentTheme` variants.
   - Use `DynamicResource` for values expected to change at runtime, especially theme-aware brushes.
   - Use `StaticResource` for fixed metrics where runtime retheming is not expected.
   - Consider a cross-platform packaged font strategy if visual consistency across Linux/macOS/Windows becomes a release requirement.

8. **Responsive layout and sample UX polish**
   - Add overflow/scroll handling for dynamic Zellij workspace headers.
   - Restore keyboard focus after Zellij workspace and stacked-pane rerenders.
   - Wrap sample dialog bodies in `ScrollViewer` where runtime/user content can grow, and allow resizing where appropriate.
   - Add or explicitly document missing `GridSplitter` behavior in fixed proof/debug layouts.

9. **Deferred design evaluation: `UserControl` versus `TemplatedControl`**
   - Do not convert `OpenCodeControl` to a `TemplatedControl` just because generic Avalonia guidance prefers templated controls for reusable libraries.
   - Current repo policy says the main UI artifact should start as one embeddable `UserControl`; move only if real host theming/template replacement requirements justify the cost.
   - If promoted later, record a separate design decision because this would be a material product/control architecture change.

## High-Impact Coverage Check

The high-impact audit themes are all represented above:

- Typed/compiled binding migration: item 2.
- Host-slot style isolation: item 3.
- Visual/defaultable property-system alignment: item 4.
- Non-blocking UI-thread dispatch/event delivery hardening: item 5.
- Accessibility semantics for custom interactive surfaces: item 6.

Items in the implementation order that were not in the high-impact list are included because they are low-risk quick wins, sample-local polish, or medium-priority cleanup discovered during the audit. They should not displace the product hardening items unless a maintainer explicitly wants a quick preliminary pass.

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

## Manual Blocker And Bypass Ledger

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| None | None | None | None | None | Not needed | Clear | Continue |

## Open Questions For Later Implementation

- Should samples be forced dark via `RequestedThemeVariant="Dark"`, or made theme-adaptive?
- Should host slot content intentionally inherit `OpenCodeControl` styling, or should it remain host-styled by default?
- Should `PlaceholderText` and `HeaderTitle` become styled properties in the first property-system pass, or should the first pass only document why they remain direct?
