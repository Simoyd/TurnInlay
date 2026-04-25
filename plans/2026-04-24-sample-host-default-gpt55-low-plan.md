# 2026-04-24 Sample Host Default GPT 5.5 Low Plan

## Status
Completed

## Why This Plan Exists
The sample host should start the black-box control path with OpenAI GPT 5.5 using the low reasoning variant by default. The change should use the existing host-facing control startup contract instead of adding a new runtime or shell abstraction.

## Authority Inputs
- `AGENTS.md`
- `docs/architecture/current-state.md`
- `docs/reference/control-contract.md`
- current product code under `src/`
- current sample host under `samples/OpenCodeAvalonia.SampleHost`
- current sample-host tests under `tests/OpenCodeAvalonia.SampleHost.Tests`

## Assumptions And Unknowns
- The live OpenCode provider catalog can expose OpenAI GPT 5.5 even though the local upstream source snapshot previously did not list it.
- The normalized model selection shape remains `providerID=openai`, `modelID=gpt-5.5`, and `variant=low`.
- The desired behavior is a sample-host startup preference, not a product-wide hard default for every downstream host using the reusable control.

## Implementation Scope
- Add a named sample-host default model selection for OpenAI GPT 5.5 low.
- Configure `OpenCodeControl.RuntimeConfiguration.PreferredModel` from the sample host before calling `StartAsync()`.
- Keep external control access explicit through the sample host's existing public `ControlSurface` property and the control's existing `RuntimeConfiguration` startup input.
- Add focused tests proving default settings and runtime configuration carry the requested preferred model.
- Update durable docs to describe the live sample-host startup default.

## Out Of Scope
- Provider authentication or connection UI.
- Validating the model exists in every local provider catalog before startup.
- Changing upstream OpenCode source or the runtime sidecar version.
- Making GPT 5.5 low a mandatory default for downstream host apps.

## Work Board
- [x] status: done | owner: this agent | file scope: `samples/OpenCodeAvalonia.SampleHost` | deliverable: sample-host default startup model is OpenAI GPT 5.5 low | verification: sample-host tests | blocker: none | done-when: `TryConfigureControlForStart()` maps the preferred model into `RuntimeConfiguration`
- [x] status: done | owner: this agent | file scope: `tests/OpenCodeAvalonia.SampleHost.Tests` | deliverable: focused assertions for the default preferred model | verification: `dotnet test OpenCodeAvalonia.sln` | blocker: none | done-when: tests fail without the mapping and pass with it
- [x] status: done | owner: this agent | file scope: `docs/architecture/current-state.md`, `docs/reference/control-contract.md`, this plan | deliverable: durable docs reflect the host startup default and existing external access path | verification: doc review plus build/test | blocker: none | done-when: docs match implementation truth

## Implementation Notes
- `SampleHostSettings.DefaultPreferredModel` is now `new OpenCodeModelSelection("openai", "gpt-5.5", "low")`.
- `MainWindow.TryConfigureControlForStart()` assigns that value to `ControlSurface.RuntimeConfiguration.PreferredModel` before the host calls `ControlSurface.StartAsync()`.
- The sample host continues to expose the embedded `OpenCodeControl` through `ControlSurface`, and downstream hosts can use the same existing control startup contract instead of a sample-only abstraction.

## Validation Results
- `dotnet build OpenCodeAvalonia.sln` passed.
- `dotnet test OpenCodeAvalonia.sln` passed.

## Validation Target
- `dotnet build OpenCodeAvalonia.sln`
- `dotnet test OpenCodeAvalonia.sln`

## Residual Risks
- If a user's configured OpenCode provider catalog uses a different GPT 5.5 model id, the runtime can still receive `openai/gpt-5.5 (low)` as the host preference but OpenCode may reject the prompt at run time.
