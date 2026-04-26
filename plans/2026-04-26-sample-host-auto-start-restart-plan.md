# Sample Host Auto-Start And Restart Plan

Date: 2026-04-26

## Goal
- Start the sample host's embedded `OpenCodeControl` automatically when the window opens.
- Keep the top configuration controls editable while the control is running.
- Apply changed top configuration only through an explicit restart action that shuts down the current control-owned session and starts a new one with the current field values.

## Scope
- Sample host UI and code-behind only, plus deterministic sample-host tests and docs.
- Preserve the reusable control contract: replacing an active built-in runtime configuration still goes through `ResetAsync()` followed by `StartAsync()`.
- Preserve host-owned navigation proof behavior around a single embedded control.

## Assumptions
- "The app" refers to the runnable sample host/debug container, not a new canonical ADE shell.
- Top-field edits are pending edits while the control is running; they should not mutate the running `OpenCodeControl.RuntimeConfiguration` until restart.
- Reset remains available as a stop/clear lifecycle action, while restart is the apply-new-configuration action.

## Implementation Checklist
- Add a test-controllable sample-host auto-start setting that defaults on for the real sample app.
- Rename the top action from Start to Restart in the visible sample UI.
- Split configuration validation from applying configuration so restart can validate pending fields before shutting down the running control.
- Auto-start after window open using the same start helper as manual startup.
- Keep workspace, storage, autosave, and host-dialog routing controls enabled while the control is running except during the narrow reset/start operation.
- Update tests to opt out of real auto-start where they inspect composition/configuration only, and add proof coverage for auto-start/restart orchestration without launching the real runtime.
- Update current-state/repo-map docs for the new sample-host behavior.

## Validation
- Run `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"`.
- Run the sample-host test project or focused tests affected by auto-start/restart behavior.

## Status
- Implemented locally.
- Focused sample-host validation passed with `dotnet test tests\\OpenCodeAvalonia.SampleHost.Tests\\OpenCodeAvalonia.SampleHost.Tests.csproj`.
- Fast-suite validation passed with `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"`.
