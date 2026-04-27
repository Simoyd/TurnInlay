# Low Variant Default Preservation Plan

## Goal
- Ensure the sample/default `openai/gpt-5.5 (low)` startup target remains visibly and functionally selected after the control starts and after the compact run-target picker is opened or model selection is reapplied.
- Determine whether the failure is display-only or runtime state loss, then fix the smallest affected seams.

## Findings
- The sample host default configuration already sets `PreferredModel = openai/gpt-5.5 (low)`.
- The runtime initializes `_preferredVariant` from `PreferredModel.Variant` and includes that variant on prompt submission while it remains set.
- The compact run-target provider/model handlers call `SetModelAsync` with only provider/model ids. The runtime currently interprets a model selection with no variant as replacing `_preferredModel` and clearing `_preferredVariant`.
- This means opening/reapplying model selection can become a real runtime bug: later prompts may omit `variant = low`, and the UI summary can then stop showing `low`.

## Implementation
- Preserve the current variant when setting a model if the target model exposes the same variant.
- Keep explicit variant clearing available through `SetVariantAsync(null)`.
- Update the compact run-target model/provider handlers to include the preserved variant in the model selection they send.
- Add targeted runtime/control tests that prove `low` survives model reapplication and prompt submission.

## Validation
- `dotnet build OpenCodeAvalonia.sln`
- `dotnet test tests\OpenCodeAvalonia.Runtime.Tests\OpenCodeAvalonia.Runtime.Tests.csproj --filter "FullyQualifiedName~PreferredLowVariantSurvivesModelReapplicationAndPromptSubmission"`
- `dotnet test tests\OpenCodeAvalonia.Controls.Tests\OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~ModelSelectorPreservesCurrentLowVariantWhenTargetModelSupportsIt"`
- `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"`
