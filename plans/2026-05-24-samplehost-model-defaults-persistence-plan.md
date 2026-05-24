# SampleHost Model Defaults And Persistence Follow-Up Plan

Date: 2026-05-24

Status: Deferred follow-up plan. Do not implement from this plan until the active pre-manual-validation RC work lands and the user explicitly promotes this plan for max-confidence review and implementation.

## Purpose

Capture the desired `ZellijSampleHost` model/default behavior without colliding with the active prevalidation RC persistence/recovery work.

The user intent is:

- On the first-ever SampleHost/app workspace, seed the app/workspace default from what OpenCode itself would choose by default if possible.
- Persist that app/workspace default in SampleHost-owned state after first launch so later starts do not depend on OpenCode global recent state.
- New workspaces inherit the current workspace's default model/variant/agent because the app should always have at least one workspace.
- New panes inherit their owning workspace default.
- Reopened persisted panes/sessions keep their own model/variant/agent and must not be overwritten by workspace defaults.

## Current Facts From Read-Only Investigation

- `ZellijSampleHost` workspace state currently lives in `samples/OpenCodeAvalonia.ZellijSampleHost/ZellijSampleTab.cs` with title, workspace path, selected layout, panes, stacked selections, and pane ordinal.
- Pane state currently lives in `samples/OpenCodeAvalonia.ZellijSampleHost/ZellijSamplePane.cs` with pane identity/title, optional workspace override, control instance, started/in-progress flags, prompt-recording flag, and applied workspace path.
- Runtime configuration is currently applied in `samples/OpenCodeAvalonia.ZellijSampleHost/MainWindow.cs` without `PreferredModel`; the startup path sets `WorkspacePath` and `ServerEndpoint = null` only.
- Last-workspace removal is already blocked in `MainWindow.cs` by `_tabs.Count == 1` guards before and after pending shutdown work, and the UI disables/remarks final-workspace removal.
- The active prevalidation RC plan currently owns SampleHost shell persistence/recovery sequencing under `plans/2026-05-21-pre-manual-validation-rc-sequence-plan.md`, including tab/workspace/layout/pane/session-id binding and conservative route-backed recovery. That work does not explicitly include per-workspace model/default persistence today.
- OpenCode's exact internal default model choice is `config.model`, then global state `model.json` recent models, then first available provider/model in `upstream/opencode/packages/opencode/src/provider/provider.ts`.
- The current OpenCode HTTP provider route returns per-provider default ids, not the exact `Provider.defaultModel()` result that includes config and recent-state precedence.
- `OpenCodeAvalonia.Runtime` currently derives `Capabilities.CurrentModel` from host `PreferredModel` or provider defaults/first model and then sends an explicit prompt `model` when submitting, so OpenCode's own default chooser usually does not run for OpenCodeAvalonia prompts.

## Desired Model

Use a three-layer default model:

1. **App default**
   - Created once for a fresh SampleHost profile.
   - Prefer the selected sidecar's exact OpenCode default model if a runtime route/seam exists.
   - If exact default is unavailable, use an explicit documented fallback strategy rather than reading OpenCode state files directly.

2. **Workspace default**
   - Stored with SampleHost workspace metadata, next to workspace title/path/layout state.
   - New workspaces copy the currently active workspace default.
   - Users can later change it through whatever SampleHost workspace settings UI exists at that time.

3. **Pane/session current selection**
   - Stored with trusted pane/session binding or discovered from the exact reopened session when safe.
   - Exact session reopen wins over workspace defaults.
   - Workspace defaults apply only to fresh pane/session startup, not to an already-bound session.

## OpenCode Default Acquisition Options

Preferred option after RC work lands:

- Add a runtime/sidecar seam that returns the selected sidecar's computed default model, ideally by calling upstream `Provider.defaultModel()` and returning provider id, model id, optional variant if available, and a source/reason such as config/recent/fallback.
- Use that seam only for first app/workspace seed when no SampleHost app default has been persisted.

Fallback options:

- Approximate from current provider bootstrap defaults. This is available today but does not exactly match OpenCode CLI behavior when `config.model` or OpenCode global recent state should win.
- Omit `model` on the first prompt and let upstream choose. This can discover the model after a prompt is sent, but it does not satisfy the user's requirement to open and close once without a prompt and still persist the first default.

Rejected option:

- Do not read or depend on OpenCode global `model.json` directly from SampleHost. It is the wrong ownership boundary for multi-workspace/multi-pane SampleHost recovery and may not be updated by OpenCodeAvalonia's prompt path.

## Implementation Shape To Reconsider Later

When promoted after the prevalidation RC branch lands:

1. Rebase/reassess against the landed SampleHost persistence model and runtime/control changes.
2. Add a SampleHost-owned app/workspace state field for default model selection, likely `OpenCodeModelSelection?` plus optional preferred agent.
3. Add or reuse a runtime seam for exact selected-sidecar default model acquisition.
4. Seed the first workspace default from persisted app default, exact sidecar default, or documented fallback in that order.
5. Copy active workspace defaults when adding a workspace.
6. Apply workspace defaults to fresh pane startup through `OpenCodeRuntimeConfiguration.PreferredModel` only when there is no trusted persisted session binding/current session model.
7. Preserve exact-session model/agent on reopen; do not overwrite it with workspace defaults.
8. Add focused tests for first-run seed, persisted app/workspace default reuse, new workspace inheritance, new pane inheritance, exact session reopen precedence, and last-workspace removal still blocked.

## Expected Overlap And Sequencing

- Do not implement the full plan in parallel with the active `ai/operator-parity-prevalidation` branch. That branch already touches runtime/control contracts and tests, and WU8 owns SampleHost persistence/recovery shape.
- A non-persistent sample-local default could be implemented in parallel, but it would not satisfy the requested durable behavior and is not recommended.
- Best sequence: merge/close out the prevalidation RC work, run max-confidence review on this plan against the landed code, then implement as a focused follow-up.

## Validation Expectations When Implemented

- Focused runtime tests for any new computed-default route/seam.
- Focused `OpenCodeAvalonia.ZellijSampleHost.Tests` for app/workspace/pane default inheritance and session reopen precedence.
- `dotnet build OpenCodeAvalonia.sln`.
- `dotnet test OpenCodeAvalonia.sln --filter "Speed!=Slow"`.
- Matching slow risk group if the implementation changes selected-sidecar runtime route behavior or recovery/session binding behavior.
- Manual UI validation remains operator-owned unless explicitly authorized for the exact app launch.

## Manual Blocker And Bypass Ledger

| Item | Status | Notes |
| --- | --- | --- |
| Active prevalidation RC work | Blocked for implementation | Wait for the active prevalidation branch to land before implementing or max-confidence-reviewing this plan. |
| Exact OpenCode default route/seam | Open design item | Current provider bootstrap is approximate; exact first-run default likely needs runtime/upstream support. |
| Manual UI validation | Not run | This plan was created as documentation only; no SampleHost GUI launch was authorized or run. |
| Fallback acceptance | Needs later decision | If an exact sidecar default seam is not worth adding, the user should explicitly accept an approximate provider-bootstrap fallback. |

## Done Ledger

| Item | Evidence |
| --- | --- |
| Read-only investigation completed | Current SampleHost state, OpenCode default behavior, runtime preferred-model behavior, and active RC overlap were inspected before writing this plan. |
| Deferred plan recorded | This file captures the desired behavior, sequencing, and implementation boundaries without changing product code. |
