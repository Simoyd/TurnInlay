# 2026-04-23 Sample Default Workspace And Model Selector Plan

## Status
Completed

## Why This Plan Exists
The sample host needs to default to the local smoke-test workspace, and the control's model selector needs to align more closely with upstream OpenCode instead of exposing one flat list of every provider model.

## Authority Inputs
- `AGENTS.md`
- `docs/architecture/current-state.md`
- `docs/reference/control-contract.md`
- `plans/2026-04-23-reference-integration-slice-design-plan.md`
- `upstream/opencode/packages/app/src/hooks/use-providers.ts`
- `upstream/opencode/packages/app/src/context/models.tsx`
- `upstream/opencode/packages/app/src/components/dialog-select-model.tsx`
- `upstream/opencode/packages/opencode/src/cli/cmd/tui/component/dialog-model.tsx`
- `upstream/opencode/packages/sdk/js/src/v2/gen/types.gen.ts`
- current product code under `src/`
- current sample host under `samples/OpenCodeAvalonia.SampleHost`

## Upstream Findings
- `/provider` returns `all`, `default`, and `connected`; connected is an array of provider ids.
- The app-side provider hook exposes `connected()` by filtering `all` through the connected id set.
- The app-side model context builds available models from `providers.connected()` only.
- The app model selector groups model rows by provider name and uses provider-filtered views when a provider is selected.
- The app fallback model comes from configured model, recent model, then connected provider defaults or first connected provider model.
- The TUI selector similarly uses connected-provider state and provider categories, and filters deprecated models from provider model rows.

## Implementation Scope
- Change the sample host default workspace to `C:\Users\operator\source\repos\chat`.
- Keep command-line `--workspace` and positional workspace overrides intact.
- Extend normalized model metadata enough for the control to display provider names without exposing raw upstream provider objects.
- Update the runtime capability load to use `/provider.connected` and provider defaults, falling back only when older provider payloads omit `connected`.
- Filter deprecated upstream models out of the picker when the upstream payload marks them as deprecated.
- Replace the flat model picker with a provider picker plus a model picker filtered to the selected connected provider.
- Preserve the existing `SetModelAsync(OpenCodeModelSelection)` contract and variant picker behavior.
- Add focused runtime/control/sample tests for connected-provider filtering, provider/model picker behavior, and the sample default workspace.

## Out Of Scope
- Provider connection/auth UI.
- OpenCode model visibility/favorite/recent management.
- Full upstream model tooltip parity, pricing badges, latest badges, provider icons, or search dialog polish.
- Host tool override/control mediation.
- Any upstream OpenCode source changes.

## Work Board
- [x] status: done | owner: root implementation agent | file scope: `samples/OpenCodeAvalonia.SampleHost` | deliverable: default workspace changed to the requested chat repo path | verification: sample-host tests | blocker: none | done-when: default settings use the requested path and overrides still work
- [x] status: done | owner: root implementation agent | file scope: `src/OpenCodeAvalonia.Core`, `src/OpenCodeAvalonia.Runtime` | deliverable: connected-provider-only model capabilities with provider names/default model selection | verification: runtime tests | blocker: none | done-when: disconnected providers do not appear in capabilities when `connected` is present
- [x] status: done | owner: root implementation agent | file scope: `src/OpenCodeAvalonia.Controls` | deliverable: two-level provider/model selector wired to existing model-selection API | verification: control tests | blocker: none | done-when: selecting provider filters models and selecting model calls `SetModelAsync`
- [x] status: done | owner: root implementation agent | file scope: docs/plans/tests | deliverable: docs and validation reflect landed behavior | verification: `dotnet build OpenCodeAvalonia.sln`, `dotnet test OpenCodeAvalonia.sln` | blocker: none | done-when: live repo truth and tests match the implementation

## Implementation Notes
- `SampleHostSettings.CreateDefault()` now uses `C:\Users\operator\source\repos\chat`; `--workspace` and positional workspace arguments still override it.
- `OpenCodeModelOption` now carries `ProviderName` and `ProviderDisplayName` so the control can show provider labels without exposing raw upstream provider objects.
- `OpenCodeRuntimeSession.LoadCapabilitiesAsync(...)` now reads `/provider.connected`, filters disconnected providers when that field is present, filters deprecated model rows, carries provider names, and chooses `/provider.default` or the first connected model when no preferred model exists.
- The initial empty-message refresh now preserves the capability-selected current model instead of clearing it before the first assistant message arrives.
- `OpenCodeControl` now renders a provider selector and a provider-filtered model selector; selecting a provider chooses the first model on that provider through the existing `SetModelAsync(OpenCodeModelSelection)` path.

## Validation Results
- `dotnet build OpenCodeAvalonia.sln` passed.
- `dotnet test OpenCodeAvalonia.sln` passed.
- Focused new coverage landed in runtime, controls, and sample-host tests.

## Validation Target
- `dotnet build OpenCodeAvalonia.sln`
- `dotnet test OpenCodeAvalonia.sln`

## Residual Risks
- The first Avalonia selector remains intentionally simpler than upstream's searchable/favorites/recent model dialog.
- Provider connection management is still outside this control pass; if no providers are connected, the picker will have no connected models to show.
- Runtime default model selection mirrors upstream's provider-default fallback but does not yet implement upstream local recent/favorite visibility behavior.
