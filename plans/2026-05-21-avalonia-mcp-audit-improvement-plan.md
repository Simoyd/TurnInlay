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
| 2026-05-23 | Implemented Lane 1 quick fixes for package evidence, sample path handling, hold cancellation/render allocation, and product converter brush caching | NuGet flat-container index for `Avalonia.Controls.ItemsRepeater` lists `12.0.0` as the latest package so `src/OpenCodeAvalonia.Controls/OpenCodeAvalonia.Controls.csproj` keeps the documented exception; `samples/OpenCodeAvalonia.ZellijSampleHost/MainWindow.cs`; `samples/OpenCodeAvalonia.ZellijSampleHost/HoldToCloseButton.cs`; focused sample/control tests passed; `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` passed; `dotnet test OpenCodeAvalonia.sln --filter "Risk=TranscriptRendering"` passed | Done |
| 2026-05-23 | Implemented Lane 2 control-scoped compiled/typed binding pilot for `OpenCodeControl.axaml` | Root `x:DataType="controls:OpenCodeControlViewModel"` and `x:CompileBindings="True"`; stable toolbar/session/task/question/decision/model item templates now declare `x:DataType`; command palette, composer attachment/suggestion, and recursive transcript template remain explicit `x:CompileBindings="False"` reflection exceptions because their contexts are private control-owned collections or mixed recursive transcript/detail contexts; all three old `RelativeSource AncestorType=ItemsControl` bindings were converted to Avalonia `$parent[ItemsControl]` syntax; `dotnet build src/OpenCodeAvalonia.Controls/OpenCodeAvalonia.Controls.csproj` passed; `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "Speed!=Slow"` passed; `dotnet test OpenCodeAvalonia.sln --filter "Risk=TranscriptRendering"` passed; `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` passed | Done |
| 2026-05-23 | Implemented Lane 3 host-slot style isolation for `OpenCodeControl` internal chrome | `src/OpenCodeAvalonia.Controls/OpenCodeControl.Styles.axaml` selectors for internal text/button/selector/input/transcript/startup chrome now require the `ocaChrome` style class or internal name plus `ocaChrome`; `src/OpenCodeAvalonia.Controls/OpenCodeControl.axaml` applies `ocaChrome` only to control-owned elements and leaves `HeaderPresenter`, `ToolbarPresenter`, and `ToolbarDetailPresenter` host content unclassified; `tests/OpenCodeAvalonia.Controls.Tests/OpenCodeControlTests.BaselineLayout.cs` adds `HostSlotContentDoesNotReceiveInternalChromeStyles`, covering host `HeaderContent`, `ToolbarContent`, and `ToolbarDetailContent` controls that reuse internal-looking classes/names; `dotnet build src/OpenCodeAvalonia.Controls/OpenCodeAvalonia.Controls.csproj` passed; focused host-slot test passed after a test resource type assertion fix; `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "Speed!=Slow"` passed; `dotnet test OpenCodeAvalonia.sln --filter "Risk=ControlRichSurface"` passed for 7 matching controls tests with no matches in unrelated projects; first `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` failed two Lane-1 sample hold tests with a `HoldToCloseButton.Render` dispatcher-access exception, exact rerun of those two tests passed, and the second full fast-suite rerun passed | Done |
| 2026-05-23 | Implemented Lane 4 `OpenCodeControl` public Avalonia property-system audit without conversions | `docs/reference/control-contract.md` now classifies each public `OpenCodeControl` Avalonia property as runtime startup contract, advanced session escape hatch, host bridge/routing contract, behavior gate, host content slot, visual text input with side effects, or read-only transcript state, and records why each remains `DirectProperty`; `src/OpenCodeAvalonia.Controls/OpenCodeControl.axaml.cs` adds a short in-code sync comment; `tests/OpenCodeAvalonia.Controls.Tests/OpenCodeControlTests.Api.cs` adds reflection/API coverage that all public Avalonia property fields remain `DirectProperty<OpenCodeControl, T>` plus default-value compatibility coverage; no current property was converted because `PlaceholderText`, `HeaderTitle`, and host content slots are not pure styleable defaults in current RC behavior; focused property API tests initially failed once because the default-value test instantiated the control outside the headless dispatcher, then passed after moving it onto `_session.Dispatch`; `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~OpenCodeControlPublicAvaloniaPropertiesRemainDirectProperties|FullyQualifiedName~OpenCodeControlPublicDirectPropertiesPreserveClrDefaults"` passed; `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "Speed!=Slow"` passed; first `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` failed the same two known Zellij hold tests with `HoldToCloseButton.Render` dispatcher-access exceptions, exact rerun passed, and the second full fast-suite rerun passed | Done |
| 2026-05-23 | Implemented Lane 5 nonblocking UI-thread lifecycle/event delivery hardening | `src/OpenCodeAvalonia.Controls/OpenCodeControl.SessionLifecycle.cs` now routes fire-and-forget public event delivery through `PostOnUiThread(...)`, preserving immediate inline execution when already on `Dispatcher.UIThread` and avoiding `Dispatcher.UIThread.InvokeAsync(...).GetAwaiter().GetResult()` for `SessionStateChanged`, `ErrorRaised`, `ApprovalRequested`, and `RecordedUserMessageStateChanged`; awaited event paths such as `PromptSubmitted`, `CancelRequested`, `MessageInvoked`, `ExternalOpenRequested`, and async `SessionNavigationRequested` continue to use awaited `InvokeAsync`; result-returning and synchronous public UI methods keep their existing synchronous marshal path because they require completion/result semantics and were not event delivery; `docs/reference/control-contract.md` records the background fire-and-forget delivery nuance; `tests/OpenCodeAvalonia.Controls.Tests/OpenCodeControlTests.Lifecycle.cs` adds/updates focused proof that background `PromptSubmitted`, combined state/approval session changes, recorded-user-message changes, and lifecycle error events are delivered on the UI thread and not lost, with state before approval ordering preserved for the combined session change; focused 4-test lifecycle filter passed; controls fast suite passed; unmodified parallel solution fast-suite attempts exposed unrelated intermittent headless/runtime/sample failures that exact reruns passed; serial `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1` passed | Done |
| 2026-05-23 | Implemented Lane 6 startup overlay accessible activation surface | `src/OpenCodeAvalonia.Controls/OpenCodeControl.axaml` replaces the startup overlay's button-like pointer `Border` activation surface with real `Button#StartupOverlayButton` content inside the existing visual panel, carrying `AutomationProperties.Name="Start OpenCode session"` and help text; `src/OpenCodeAvalonia.Controls/OpenCodeControl.StartupOverlay.cs` routes focus to the real button when the power-icon startup action is available, disables it while startup is already in progress, and raises `StartupRequested` from the button click path instead of custom panel pointer/key handlers; `tests/OpenCodeAvalonia.Controls.Tests/OpenCodeControlTests.Lifecycle.cs` proves the overlay action is a real focusable/enabled `Button` with automation name/help text, Enter-key activation, and disabled state during in-flight startup; `dotnet build src/OpenCodeAvalonia.Controls/OpenCodeAvalonia.Controls.csproj` first failed on a conditional focus-target type inference error, then passed after using `InputElement`; focused 3-test startup overlay filter passed; controls fast suite passed; first serial solution fast suite failed one unrelated controls headless-session dispose case and the known Zellij hold render dispatcher-access case, both exact reruns passed, and the second serial `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1` passed | Done |
| 2026-05-23 | Implemented Lane 7 narrow `OpenCodeControl` resource hygiene pass | `src/OpenCodeAvalonia.Controls/OpenCodeControl.Resources.axaml` now owns repeated internal popup, selector-hover, tool-chip/detail, transcript-bubble, markdown, error-text, info-card, and pill-radius resources without documenting them as a stable public theming API; `OpenCodeControl.axaml` and `OpenCodeControl.Styles.axaml` replace obvious repeated literals with `StaticResource` references for fixed internal values; broader typography, density/font strategy, startup overlay acrylic/scrim/shadow metrics, one-off semantic card colors, and resource taxonomy remain local/future scope; `tests/OpenCodeAvalonia.Controls.Tests/OpenCodeControlTests.BaselineLayout.cs` extends representative resource application coverage for the new popup/tool/pill resources; `dotnet build src/OpenCodeAvalonia.Controls/OpenCodeAvalonia.Controls.csproj` passed; focused `VerticalitySpacingResourcesAreAppliedToRepresentativeSurfaces` test passed; controls fast suite passed; `Risk=ControlRichSurface` passed for 7 matching controls tests with no matches in unrelated projects; `Risk=TranscriptRendering` passed for 9 matching controls tests with no matches in unrelated projects; serial solution fast-suite attempts repeatedly failed only the known prior-lane Zellij `HoldToCloseButton.Render` dispatcher-access tests, and exact reruns of `WorkspaceRemovalHoldShutsDownStartedPanesAndDisablesFinalWorkspaceRemoval` plus `WorkspaceRemovalHoldCanCompleteFromKeyboard` passed | Done |
| 2026-05-23 | Implemented Lane 8 sample-local Zellij responsive/interaction polish and fixed the hold-render dispatcher flake | `samples/OpenCodeAvalonia.ZellijSampleHost/HoldToCloseButton.cs` now uses immutable drawing resources (`ImmutablePen` plus `ImmutableSolidColorBrush`) and draws the active hold arc with line segments instead of creating dispatcher-bound `StreamGeometry` or using dispatcher-bound `Pen` state during `Render`; the first full Zellij fast run after removing `StreamGeometry` reproduced the blocker in both prior failing hold tests because `DrawingContext.DrawLine` still read `Pen.Brush` from a dispatcher-bound `Pen`, then exact reruns passed after switching to `ImmutablePen`; `samples/OpenCodeAvalonia.ZellijSampleHost/MainWindow.cs` wraps dynamic workspace headers in a placement-aware `ScrollViewer`, restores focus by automation name after workspace/stacked-pane rerenders, and wraps workspace/add/rename/pane-workspace dialog bodies in vertical `ScrollViewer`s with resizable dialog shells where appropriate; `tests/OpenCodeAvalonia.ZellijSampleHost.Tests/ZellijSampleHostTests.cs` updates focused coverage for top/left header scroll behavior, workspace and stacked-pane focus restore, resizable/scrollable dialogs, and the two previously intermittent hold tests; focused 8-test Zellij filter passed; `dotnet test tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj --filter "Speed!=Slow"` passed; exact hold rerun passed; serial `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1` passed; standard `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` passed | Done |
| 2026-05-23 | Implemented Lane 8 follow-up Zellij focus-restore safety fix | `samples/OpenCodeAvalonia.ZellijSampleHost/MainWindow.cs` now captures/restores rerender focus only through private sample-chrome `FocusRestoreTarget` records for workspace select/remove/add buttons and stacked-pane select buttons, keyed by workspace id or `stackGroupId` plus pane id; restore searches only the workspace-header and pane-grid chrome roots and prunes embedded `OpenCodeControl` subtrees instead of scanning the whole window by `AutomationProperties.Name`; `tests/OpenCodeAvalonia.ZellijSampleHost.Tests/ZellijSampleHostTests.cs` adds duplicate-name regressions for same-title workspaces, same-title stacked panes, and an embedded `OpenCodeControl` with a duplicate chrome automation name; focused 5-test filter passed; `dotnet test tests/OpenCodeAvalonia.ZellijSampleHost.Tests/OpenCodeAvalonia.ZellijSampleHost.Tests.csproj --filter "Speed!=Slow"` passed; standard `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"` failed once on unrelated `OpenCodeControlTests.ContextHeaderUpdatesFromInputTokenDiagnosticOnTranscriptChange` `HeadlessUnitTestSession.Dispose` null reference while Zellij tests passed, exact rerun of that controls test passed, and serial `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow" -m:1` passed | Done |

## Manual Blocker And Bypass Ledger

| Item | Requirement at risk | Needed manual decision/resource | Why agent cannot supply it | Bypass/fallback used or proposed | User confirmation state | Current status | Next honest action |
| --- | --- | --- | --- | --- | --- | --- | --- |
| None | None | None | None | None | Not needed | Clear | Continue |

## Defaults For Later Implementation

- Samples stay dark-first/local for RC unless a specific sample task promotes theme-adaptive behavior.
- Host slot content should be isolated from internal broad control styles by default; document any intentional inheritance.
- `PlaceholderText`, `HeaderTitle`, and the host content slots stay direct properties after the Lane 4 audit because their current behavior is not pure styleable defaulting; full public theme/customization contract design belongs to the advanced plan.
- `AvaloniaUseCompiledBindingsByDefault` is a gated main-plan framework-quality decision after control-scoped migration and exception inventory, not a power-user feature.
