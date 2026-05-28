# Send/Stop Composer Button Width Plan

Date: 2026-05-28

## Scope

Restore the composer primary action text to stable `Send`/`Stop` labels while preserving active-run follow-up routing behind the `Send` action. In compact/folded composer layout, the two primary action buttons must remain equal width.

## Done Ledger

| Item | State | Evidence |
| --- | --- | --- |
| Remove visible `Follow up` send-button label | Complete | `SubmitButton` content is fixed to `Send`; active follow-up state still controls tooltip/automation help and routing. |
| Preserve active-run follow-up route | Complete | Existing `CanSubmitActiveRunFollowUp` and `SubmitActiveRunFollowUpAsync(...)` path unchanged. |
| Prove compact equal-width behavior | Complete | Active-run composer test now uses compact width and asserts `Send`/`Stop` content plus equal button bounds. |
| Update current docs | Complete | Current-state, control-contract, and plan routing docs now describe stable visible `Send` labeling. |

## Manual Blocker And Bypass Ledger

| Blocker or Bypass | Status | Notes |
| --- | --- | --- |
| Manual screenshot/UI smoke | Not run | Agent is not authorized to launch GUI hosts; headless layout test covers compact equal width. |

## Validation

- `dotnet test tests/OpenCodeAvalonia.Controls.Tests/OpenCodeAvalonia.Controls.Tests.csproj --filter "FullyQualifiedName~ComposerSendsPromptOnlyActiveRunFollowUpWithStopStillAvailable|FullyQualifiedName~ComposerMovesPrimaryActionsToRightRailWhenNarrow|FullyQualifiedName~ComposerPrimaryActionsUseCompactDensityResourcesInWideLayout"`: passed, 3/3.
- `dotnet build OpenCodeAvalonia.sln -m:1`: passed with existing extra-cert warning.
- `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"`: passed, 809/809.
- `git diff --check`: passed.
- Conflict-marker scan for changed source/docs: passed.
- Added-line secret-pattern scan: passed.
